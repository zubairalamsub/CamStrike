using Unity.Netcode;

namespace CamStrike
{
    public enum MatchPhase : byte { Lobby, Countdown, Playing, Results }

    /// <summary>First byte of every network message.</summary>
    public enum MsgType : byte
    {
        // client -> host
        Hello = 1,
        Ready = 2,
        Fire = 3,
        Weapon = 4,
        // host -> clients
        Snapshot = 20,
        Event = 21,
    }

    public enum GameEventType : byte { Hit, Kill, Respawn, MatchStart, MatchEnd, PlayerJoined, PlayerLeft }

    /// <summary>Everything the game shows about one player. The host owns the real values.</summary>
    public class PlayerState
    {
        public ulong Id;
        public string Name = "Player";
        public bool Ready;
        public int Health = 100;
        public int Kills;
        public int Deaths;
        public bool Alive = true;
        public float RespawnIn;
        public int Shots;
        public int Hits;
        public int Headshots;
        public byte Weapon;

        // host-only bookkeeping (not sent)
        public float FireTokens = 3f;
        public float LastFireTime;

        public float Accuracy => Shots == 0 ? 0f : Hits / (float)Shots;

        public void Write(FastBufferWriter w)
        {
            w.WriteValueSafe(Id);
            w.WriteValueSafe(Name ?? "");
            w.WriteValueSafe(Ready);
            w.WriteValueSafe(Health);
            w.WriteValueSafe(Kills);
            w.WriteValueSafe(Deaths);
            w.WriteValueSafe(Alive);
            w.WriteValueSafe(RespawnIn);
            w.WriteValueSafe(Shots);
            w.WriteValueSafe(Hits);
            w.WriteValueSafe(Headshots);
            w.WriteValueSafe(Weapon);
        }

        public static PlayerState Read(FastBufferReader r)
        {
            var p = new PlayerState();
            r.ReadValueSafe(out p.Id);
            r.ReadValueSafe(out p.Name);
            r.ReadValueSafe(out p.Ready);
            r.ReadValueSafe(out p.Health);
            r.ReadValueSafe(out p.Kills);
            r.ReadValueSafe(out p.Deaths);
            r.ReadValueSafe(out p.Alive);
            r.ReadValueSafe(out p.RespawnIn);
            r.ReadValueSafe(out p.Shots);
            r.ReadValueSafe(out p.Hits);
            r.ReadValueSafe(out p.Headshots);
            r.ReadValueSafe(out p.Weapon);
            return p;
        }
    }

    /// <summary>Something that just happened, sent by the host so every phone can play sounds and show feedback.</summary>
    public struct GameEvent
    {
        public GameEventType Type;
        public ulong Shooter;
        public ulong Victim;
        public int Damage;
        public bool Headshot;
        public byte Weapon;
        public string Text;

        public void Write(FastBufferWriter w)
        {
            w.WriteValueSafe((byte)Type);
            w.WriteValueSafe(Shooter);
            w.WriteValueSafe(Victim);
            w.WriteValueSafe(Damage);
            w.WriteValueSafe(Headshot);
            w.WriteValueSafe(Weapon);
            w.WriteValueSafe(Text ?? "");
        }

        public static GameEvent Read(FastBufferReader r)
        {
            var e = new GameEvent();
            r.ReadValueSafe(out byte t);
            e.Type = (GameEventType)t;
            r.ReadValueSafe(out e.Shooter);
            r.ReadValueSafe(out e.Victim);
            r.ReadValueSafe(out e.Damage);
            r.ReadValueSafe(out e.Headshot);
            r.ReadValueSafe(out e.Weapon);
            r.ReadValueSafe(out e.Text);
            return e;
        }
    }

    public static class Rules
    {
        public const int MaxPlayers = 2;
        public const int MaxHealth = 100;
        public const int KillTarget = 10;
        public const float MatchSeconds = 300f;
        public const float CountdownSeconds = 3f;
        public const float RespawnSeconds = 5f;
        public const ushort GamePort = 7777;
        public const ushort DiscoveryPort = 47777;
    }
}
