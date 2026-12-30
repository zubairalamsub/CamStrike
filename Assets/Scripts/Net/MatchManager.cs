using System;
using System.Collections.Generic;
using System.Linq;
using Unity.Netcode;
using UnityEngine;

namespace CamStrike
{
    /// <summary>
    /// Runs the match. On the host phone it is the referee (health, kills, timer, respawns) and sends snapshots;
    /// on the other phone it mirrors the latest snapshot. Practice mode runs the same rules offline with no opponent.
    /// </summary>
    public class MatchManager : MonoBehaviour
    {
        public static MatchManager Instance { get; private set; }

        public MatchPhase Phase { get; private set; } = MatchPhase.Lobby;
        public float TimeLeft { get; private set; }
        public float CountdownLeft { get; private set; }
        public bool Practice { get; private set; }
        public string EndReason { get; private set; } = "";
        public ulong WinnerId { get; private set; } = ulong.MaxValue;

        public readonly List<PlayerState> Players = new List<PlayerState>();

        /// <summary>Phase, timer or player list changed.</summary>
        public event Action StateChanged;
        /// <summary>A hit, kill, respawn etc. happened.</summary>
        public event Action<GameEvent> EventReceived;

        ConnectionManager conn;
        WeaponLibrary weapons;
        float nextSnapshot;
        bool dirty;

        public bool IsAuthority => Practice || (conn != null && conn.IsHost);
        public ulong LocalId => Practice ? 0 : conn.LocalId;
        public PlayerState Local => Find(LocalId);
        public PlayerState Opponent
        {
            get
            {
                ulong me = LocalId;
                foreach (var p in Players) if (p.Id != me) return p;
                return null;
            }
        }
        public PlayerState Find(ulong id)
        {
            foreach (var p in Players) if (p.Id == id) return p;
            return null;
        }

        public void Init(ConnectionManager connection, WeaponLibrary library)
        {
            Instance = this;
            conn = connection;
            weapons = library;
            conn.MessageReceived += OnMessage;
            conn.ClientConnected += OnClientConnected;
            conn.ClientDisconnected += OnClientDisconnected;
        }

        // ---------------------------------------------------------------- session control (local phone)

        public bool HostGame()
        {
            ResetSession(false);
            if (!conn.StartHost()) return false;
            AddPlayer(conn.LocalId, SoundSettings.PlayerName).Weapon = (byte)SoundSettings.StartWeapon;
            return true;
        }

        public bool JoinGame(string ip, ushort port)
        {
            ResetSession(false);
            return conn.StartClient(ip, port);
        }

        public void StartPractice()
        {
            ResetSession(true);
            AddPlayer(0, SoundSettings.PlayerName);
            Local.Weapon = (byte)SoundSettings.StartWeapon;
            Phase = MatchPhase.Playing;
            TimeLeft = 0f; // no time limit
            Raise(new GameEvent { Type = GameEventType.MatchStart });
            Changed();
        }

        public void Leave()
        {
            if (!Practice) conn.Shutdown();
            ResetSession(false);
            Changed();
        }

        void ResetSession(bool practice)
        {
            Practice = practice;
            Players.Clear();
            Phase = MatchPhase.Lobby;
            TimeLeft = 0f;
            CountdownLeft = 0f;
            EndReason = "";
            WinnerId = ulong.MaxValue;
        }

        // ---------------------------------------------------------------- actions from this phone

        public void SetReady(bool ready)
        {
            if (IsAuthority) HandleReady(LocalId, ready);
            else Send(MsgType.Ready, w => w.WriteValueSafe(ready));
        }

        public void SetWeapon(int index)
        {
            if (IsAuthority) HandleWeapon(LocalId, (byte)index);
            else Send(MsgType.Weapon, w => w.WriteValueSafe((byte)index));
        }

        /// <summary>Report a shot: how many pellets landed on the body and on the head of the person in view.</summary>
        public void Fire(int weapon, int bodyPellets, int headPellets)
        {
            if (IsAuthority) HandleFire(LocalId, (byte)weapon, (byte)bodyPellets, (byte)headPellets);
            else Send(MsgType.Fire, w =>
            {
                w.WriteValueSafe((byte)weapon);
                w.WriteValueSafe((byte)bodyPellets);
                w.WriteValueSafe((byte)headPellets);
            });
        }

        /// <summary>Host only: go back to the lobby for another round.</summary>
        public void Rematch()
        {
            if (!IsAuthority) return;
            if (Practice) { StartPractice(); return; }
            Phase = MatchPhase.Lobby;
            foreach (var p in Players) { p.Ready = false; ResetStats(p); }
            EndReason = "";
            WinnerId = ulong.MaxValue;
            Changed();
        }

        void Send(MsgType type, Action<FastBufferWriter> body)
        {
            using var w = ConnectionManager.NewMessage(type, body);
            conn.SendToHost(w);
        }

        // ---------------------------------------------------------------- network in

        void OnClientConnected(ulong id)
        {
            if (conn.IsHost)
            {
                if (id != conn.LocalId && Find(id) == null) AddPlayer(id, "Player");
                return;
            }
            // we are the joining phone and just got in: introduce ourselves
            if (id == conn.LocalId)
                Send(MsgType.Hello, w =>
                {
                    w.WriteValueSafe(SoundSettings.PlayerName);
                    w.WriteValueSafe((byte)SoundSettings.StartWeapon);
                });
        }

        void OnClientDisconnected(ulong id)
        {
            if (!conn.IsHost) return;
            var p = Find(id);
            if (p == null) return;
            Players.Remove(p);
            Raise(new GameEvent { Type = GameEventType.PlayerLeft, Victim = id, Text = p.Name });
            if (Phase == MatchPhase.Playing || Phase == MatchPhase.Countdown)
                EndMatch($"{p.Name} left the game.");
            Changed();
        }

        void OnMessage(ulong sender, MsgType type, FastBufferReader r)
        {
            if (conn.IsHost)
            {
                switch (type)
                {
                    case MsgType.Hello:
                    {
                        r.ReadValueSafe(out string name);
                        r.ReadValueSafe(out byte weapon);
                        var p = Find(sender) ?? AddPlayer(sender, name);
                        p.Name = string.IsNullOrWhiteSpace(name) ? "Player" : name.Substring(0, Mathf.Min(16, name.Length));
                        p.Weapon = ClampWeapon(weapon);
                        Raise(new GameEvent { Type = GameEventType.PlayerJoined, Shooter = sender, Text = p.Name });
                        Changed();
                        break;
                    }
                    case MsgType.Ready:
                        r.ReadValueSafe(out bool ready);
                        HandleReady(sender, ready);
                        break;
                    case MsgType.Weapon:
                        r.ReadValueSafe(out byte wi);
                        HandleWeapon(sender, wi);
                        break;
                    case MsgType.Fire:
                        r.ReadValueSafe(out byte fw);
                        r.ReadValueSafe(out byte body);
                        r.ReadValueSafe(out byte head);
                        HandleFire(sender, fw, body, head);
                        break;
                }
                return;
            }

            switch (type)
            {
                case MsgType.Snapshot:
                    ReadSnapshot(r);
                    StateChanged?.Invoke();
                    break;
                case MsgType.Event:
                    EventReceived?.Invoke(GameEvent.Read(r));
                    break;
            }
        }

        // ---------------------------------------------------------------- referee rules (host / practice)

        PlayerState AddPlayer(ulong id, string name)
        {
            var p = new PlayerState { Id = id, Name = name };
            Players.Add(p);
            dirty = true;
            return p;
        }

        byte ClampWeapon(byte w) => (byte)Mathf.Clamp(w, 0, weapons.Count - 1);

        void HandleReady(ulong id, bool ready)
        {
            var p = Find(id);
            if (p == null || Phase != MatchPhase.Lobby) return;
            p.Ready = ready;
            Changed();
            if (Players.Count == Rules.MaxPlayers && Players.All(x => x.Ready)) BeginCountdown();
        }

        void HandleWeapon(ulong id, byte index)
        {
            var p = Find(id);
            if (p == null) return;
            p.Weapon = ClampWeapon(index);
            dirty = true;
        }

        void HandleFire(ulong shooterId, byte weaponIndex, byte body, byte head)
        {
            var shooter = Find(shooterId);
            if (shooter == null || Phase != MatchPhase.Playing || !shooter.Alive) return;

            var w = weapons.Get(ClampWeapon(weaponIndex));
            // Reject shots faster than the weapon can fire. A small burst allowance absorbs
            // shots that arrive bunched together over Wi-Fi.
            float now = Time.time;
            shooter.FireTokens = Mathf.Min(3f, shooter.FireTokens + (now - shooter.LastFireTime) * w.fireRate * 1.15f);
            shooter.LastFireTime = now;
            if (shooter.FireTokens < 1f) return;
            shooter.FireTokens -= 1f;

            int pellets = Mathf.Max(1, w.pellets);
            head = (byte)Mathf.Min(head, pellets);
            body = (byte)Mathf.Min(body, pellets - head);

            shooter.Shots++;
            dirty = true;
            if (body + head == 0) return;

            shooter.Hits++;
            if (head > 0) shooter.Headshots++;
            int damage = Mathf.RoundToInt(body * w.damage + head * w.damage * w.headshotMultiplier);

            if (Practice)
            {
                Raise(new GameEvent { Type = GameEventType.Hit, Shooter = shooterId, Victim = ulong.MaxValue, Damage = damage, Headshot = head > 0, Weapon = weaponIndex });
                return;
            }

            // Two-player game: the person in view is the other player.
            var victim = Players.FirstOrDefault(p => p.Id != shooterId);
            if (victim == null || !victim.Alive) return;

            victim.Health = Mathf.Max(0, victim.Health - damage);
            Raise(new GameEvent { Type = GameEventType.Hit, Shooter = shooterId, Victim = victim.Id, Damage = damage, Headshot = head > 0, Weapon = weaponIndex });

            if (victim.Health == 0)
            {
                victim.Alive = false;
                victim.Deaths++;
                victim.RespawnIn = Rules.RespawnSeconds;
                shooter.Kills++;
                Raise(new GameEvent { Type = GameEventType.Kill, Shooter = shooterId, Victim = victim.Id, Headshot = head > 0, Weapon = weaponIndex });
                if (shooter.Kills >= Rules.KillTarget) EndMatch($"{shooter.Name} reached {Rules.KillTarget} kills!");
            }
            Changed();
        }

        void BeginCountdown()
        {
            Phase = MatchPhase.Countdown;
            CountdownLeft = Rules.CountdownSeconds;
            foreach (var p in Players) ResetStats(p);
            Changed();
        }

        static void ResetStats(PlayerState p)
        {
            p.Health = Rules.MaxHealth;
            p.Alive = true;
            p.RespawnIn = 0;
            p.Kills = p.Deaths = p.Shots = p.Hits = p.Headshots = 0;
            p.FireTokens = 3f;
        }

        void EndMatch(string reason)
        {
            Phase = MatchPhase.Results;
            EndReason = reason;
            var best = Players.OrderByDescending(p => p.Kills).ThenBy(p => p.Deaths).ToList();
            bool tie = best.Count >= 2 && best[0].Kills == best[1].Kills && best[0].Deaths == best[1].Deaths;
            WinnerId = best.Count == 0 || tie ? ulong.MaxValue : best[0].Id;
            Raise(new GameEvent { Type = GameEventType.MatchEnd, Shooter = WinnerId, Text = reason });
            Changed();
        }

        void Update()
        {
            if (!IsAuthority) return;
            if (!Practice && !conn.IsOnline) return;

            switch (Phase)
            {
                case MatchPhase.Countdown:
                    CountdownLeft -= Time.deltaTime;
                    if (CountdownLeft <= 0f)
                    {
                        Phase = MatchPhase.Playing;
                        TimeLeft = Rules.MatchSeconds;
                        Raise(new GameEvent { Type = GameEventType.MatchStart });
                        Changed();
                    }
                    break;

                case MatchPhase.Playing:
                    if (!Practice)
                    {
                        TimeLeft -= Time.deltaTime;
                        if (TimeLeft <= 0f) { TimeLeft = 0f; EndMatch("Time is up!"); break; }
                    }
                    foreach (var p in Players)
                    {
                        if (p.Alive) continue;
                        p.RespawnIn -= Time.deltaTime;
                        if (p.RespawnIn <= 0f)
                        {
                            p.Alive = true;
                            p.Health = Rules.MaxHealth;
                            p.RespawnIn = 0f;
                            Raise(new GameEvent { Type = GameEventType.Respawn, Victim = p.Id });
                            dirty = true;
                        }
                    }
                    break;
            }

            // Regular snapshots keep timers smooth on the other phone; changes are sent right away.
            if (dirty || Time.unscaledTime >= nextSnapshot)
            {
                nextSnapshot = Time.unscaledTime + 0.2f;
                dirty = false;
                SendSnapshot();
                StateChanged?.Invoke();
            }
        }

        void Changed()
        {
            dirty = true;
            StateChanged?.Invoke();
        }

        /// <summary>Show an event on this phone and, on the host, send it to the other phone.</summary>
        void Raise(GameEvent e)
        {
            EventReceived?.Invoke(e);
            if (Practice || conn == null || !conn.IsHost) return;
            using var w = ConnectionManager.NewMessage(MsgType.Event, e.Write);
            conn.SendToClients(w);
        }

        void SendSnapshot()
        {
            if (Practice || !conn.IsHost) return;
            using var w = ConnectionManager.NewMessage(MsgType.Snapshot, WriteSnapshot);
            conn.SendToClients(w);
        }

        void WriteSnapshot(FastBufferWriter w)
        {
            w.WriteValueSafe((byte)Phase);
            w.WriteValueSafe(TimeLeft);
            w.WriteValueSafe(CountdownLeft);
            w.WriteValueSafe(EndReason ?? "");
            w.WriteValueSafe(WinnerId);
            w.WriteValueSafe((byte)Players.Count);
            foreach (var p in Players) p.Write(w);
        }

        void ReadSnapshot(FastBufferReader r)
        {
            r.ReadValueSafe(out byte phase);
            r.ReadValueSafe(out float timeLeft);
            r.ReadValueSafe(out float countdown);
            r.ReadValueSafe(out string reason);
            r.ReadValueSafe(out ulong winner);
            r.ReadValueSafe(out byte count);
            Phase = (MatchPhase)phase;
            TimeLeft = timeLeft;
            CountdownLeft = countdown;
            EndReason = reason;
            WinnerId = winner;
            Players.Clear();
            for (int i = 0; i < count; i++) Players.Add(PlayerState.Read(r));
        }
    }
}
