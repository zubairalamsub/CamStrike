using System;
using Unity.Collections;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;

namespace CamStrike
{
    /// <summary>
    /// Starts and stops the network (host or join) and carries game messages.
    /// No networked prefabs are used: all game state travels as small custom messages,
    /// which keeps the project buildable entirely from code.
    /// </summary>
    public class ConnectionManager : MonoBehaviour
    {
        const string Channel = "camstrike";

        public static ConnectionManager Instance { get; private set; }

        public NetworkManager Net { get; private set; }
        UnityTransport transport;

        /// <summary>(sender, type, reader). Fired on the host for client messages, and on clients for host messages.</summary>
        public event Action<ulong, MsgType, FastBufferReader> MessageReceived;
        public event Action<ulong> ClientConnected;
        public event Action<ulong> ClientDisconnected;
        /// <summary>Fired on a client when it loses the host, with a reason to show.</summary>
        public event Action<string> ConnectionLost;

        public bool IsOnline => Net != null && (Net.IsServer || Net.IsClient);
        public bool IsHost => Net != null && Net.IsServer;
        public ulong LocalId => Net != null && IsOnline ? Net.LocalClientId : 0;

        void Awake()
        {
            Instance = this;
            transport = gameObject.AddComponent<UnityTransport>();
            // Give up on a wrong IP after ~10 s instead of the default minute.
            transport.ConnectTimeoutMS = 1000;
            transport.MaxConnectAttempts = 10;
            Net = gameObject.AddComponent<NetworkManager>();
            Net.NetworkConfig = new NetworkConfig
            {
                NetworkTransport = transport,
                EnableSceneManagement = false,
                ConnectionApproval = true,
                TickRate = 30,
                ClientConnectionBufferTimeout = 10,
            };
            Net.ConnectionApprovalCallback = Approve;
            Net.OnClientConnectedCallback += OnConnected;
            Net.OnClientDisconnectCallback += OnDisconnected;
        }

        void Approve(NetworkManager.ConnectionApprovalRequest req, NetworkManager.ConnectionApprovalResponse resp)
        {
            bool full = Net.ConnectedClientsIds.Count >= Rules.MaxPlayers;
            bool inMatch = MatchManager.Instance != null && MatchManager.Instance.Phase != MatchPhase.Lobby;
            resp.Approved = !full && !inMatch;
            resp.CreatePlayerObject = false;
            resp.Pending = false;
            if (full) resp.Reason = "Game is full (2 players).";
            else if (inMatch) resp.Reason = "A match is already running.";
        }

        public bool StartHost()
        {
            Shutdown();
            transport.SetConnectionData("127.0.0.1", Rules.GamePort, "0.0.0.0");
            if (!Net.StartHost()) return false;
            RegisterHandler();
            return true;
        }

        public bool StartClient(string ip, ushort port)
        {
            Shutdown();
            transport.SetConnectionData(ip, port);
            if (!Net.StartClient()) return false;
            RegisterHandler();
            return true;
        }

        public void Shutdown()
        {
            if (Net == null || !IsOnline) return;
            try { Net.CustomMessagingManager?.UnregisterNamedMessageHandler(Channel); } catch { }
            Net.Shutdown();
        }

        void RegisterHandler()
        {
            Net.CustomMessagingManager.RegisterNamedMessageHandler(Channel, (sender, reader) =>
            {
                reader.ReadValueSafe(out byte type);
                MessageReceived?.Invoke(sender, (MsgType)type, reader);
            });
        }

        void OnConnected(ulong id) => ClientConnected?.Invoke(id);

        void OnDisconnected(ulong id)
        {
            if (!Net.IsServer && (id == Net.LocalClientId || id == NetworkManager.ServerClientId))
            {
                var reason = string.IsNullOrEmpty(Net.DisconnectReason) ? "Lost connection to the host." : Net.DisconnectReason;
                ConnectionLost?.Invoke(reason);
                return;
            }
            ClientDisconnected?.Invoke(id);
        }

        /// <summary>Builds a message: type byte followed by whatever <paramref name="body"/> writes.</summary>
        public static FastBufferWriter NewMessage(MsgType type, Action<FastBufferWriter> body)
        {
            var w = new FastBufferWriter(256, Allocator.Temp, 16 * 1024);
            w.WriteValueSafe((byte)type);
            body?.Invoke(w);
            return w;
        }

        /// <summary>Send from host to one client (never to itself: the host handles its own actions directly).</summary>
        public void SendTo(ulong clientId, FastBufferWriter w)
        {
            if (!IsOnline || clientId == Net.LocalClientId) return;
            Net.CustomMessagingManager.SendNamedMessage(Channel, clientId, w, NetworkDelivery.ReliableSequenced);
        }

        /// <summary>Send from host to every connected client except itself.</summary>
        public void SendToClients(FastBufferWriter w)
        {
            if (!IsHost) return;
            foreach (var id in Net.ConnectedClientsIds)
                if (id != Net.LocalClientId)
                    Net.CustomMessagingManager.SendNamedMessage(Channel, id, w, NetworkDelivery.ReliableSequenced);
        }

        /// <summary>Send from a client to the host.</summary>
        public void SendToHost(FastBufferWriter w)
        {
            if (!IsOnline || IsHost) return;
            Net.CustomMessagingManager.SendNamedMessage(Channel, NetworkManager.ServerClientId, w, NetworkDelivery.ReliableSequenced);
        }
    }
}
