using System;
using System.Collections.Generic;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text;
using UnityEngine;

namespace CamStrike
{
    /// <summary>
    /// Finds games on the same Wi-Fi or phone hotspot without typing an IP.
    /// The host shouts "CAMSTRIKE|name|port" once a second over UDP broadcast; joiners listen for it.
    /// </summary>
    public class LanDiscovery : MonoBehaviour
    {
        public class FoundHost
        {
            public string Name;
            public string Address;
            public ushort Port;
            public float LastSeen;
        }

        const string Magic = "CAMSTRIKE";

        UdpClient sender;
        UdpClient listener;
        float nextBeacon;
        string hostName;
        readonly Dictionary<string, FoundHost> found = new Dictionary<string, FoundHost>();
        readonly Queue<(string msg, string ip)> inbox = new Queue<(string, string)>();

        public bool IsAdvertising => sender != null;
        public bool IsListening => listener != null;

        public IEnumerable<FoundHost> Hosts
        {
            get
            {
                foreach (var h in found.Values)
                    if (Time.unscaledTime - h.LastSeen < 4f) yield return h;
            }
        }

        public void StartAdvertising(string name)
        {
            StopAll();
            hostName = name.Replace("|", "/");
            try
            {
                sender = new UdpClient();
                sender.EnableBroadcast = true;
            }
            catch (Exception e)
            {
                Debug.LogWarning("[LanDiscovery] Could not start advertising: " + e.Message);
                sender = null;
            }
        }

        public void StartListening()
        {
            StopAll();
            found.Clear();
            try
            {
                listener = new UdpClient();
                listener.Client.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
                listener.Client.Bind(new IPEndPoint(IPAddress.Any, Rules.DiscoveryPort));
                listener.EnableBroadcast = true;
                listener.BeginReceive(OnReceive, listener);
            }
            catch (Exception e)
            {
                Debug.LogWarning("[LanDiscovery] Could not listen for games: " + e.Message);
                listener = null;
            }
        }

        public void StopAll()
        {
            try { sender?.Close(); } catch { }
            try { listener?.Close(); } catch { }
            sender = null;
            listener = null;
        }

        void OnDestroy() => StopAll();

        void Update()
        {
            if (sender != null && Time.unscaledTime >= nextBeacon)
            {
                nextBeacon = Time.unscaledTime + 1f;
                SendBeacon();
            }

            lock (inbox)
            {
                while (inbox.Count > 0)
                {
                    var (msg, ip) = inbox.Dequeue();
                    var parts = msg.Split('|');
                    if (parts.Length < 3 || parts[0] != Magic) continue;
                    if (!ushort.TryParse(parts[2], out var port)) continue;
                    if (!found.TryGetValue(ip, out var h)) found[ip] = h = new FoundHost();
                    h.Name = parts[1];
                    h.Address = ip;
                    h.Port = port;
                    h.LastSeen = Time.unscaledTime;
                }
            }
        }

        void SendBeacon()
        {
            var bytes = Encoding.UTF8.GetBytes($"{Magic}|{hostName}|{Rules.GamePort}");
            foreach (var target in BroadcastTargets())
            {
                try { sender.Send(bytes, bytes.Length, new IPEndPoint(target, Rules.DiscoveryPort)); }
                catch { /* some interfaces refuse broadcast; the others still work */ }
            }
        }

        void OnReceive(IAsyncResult ar)
        {
            var client = (UdpClient)ar.AsyncState;
            try
            {
                IPEndPoint from = null;
                var data = client.EndReceive(ar, ref from);
                lock (inbox) inbox.Enqueue((Encoding.UTF8.GetString(data), from.Address.ToString()));
                client.BeginReceive(OnReceive, client);
            }
            catch (ObjectDisposedException) { }
            catch (Exception e) { Debug.LogWarning("[LanDiscovery] " + e.Message); }
        }

        /// <summary>255.255.255.255 plus each local subnet's broadcast address (phone hotspots often need the latter).</summary>
        static List<IPAddress> BroadcastTargets()
        {
            var list = new List<IPAddress> { IPAddress.Broadcast };
            foreach (var (ip, mask) in LocalAddresses())
            {
                var a = ip.GetAddressBytes();
                var m = mask.GetAddressBytes();
                var b = new byte[4];
                for (int i = 0; i < 4; i++) b[i] = (byte)(a[i] | ~m[i]);
                list.Add(new IPAddress(b));
            }
            return list;
        }

        static IEnumerable<(IPAddress ip, IPAddress mask)> LocalAddresses()
        {
            var result = new List<(IPAddress, IPAddress)>();
            try
            {
                foreach (var ni in NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (ni.OperationalStatus != OperationalStatus.Up) continue;
                    if (ni.NetworkInterfaceType == NetworkInterfaceType.Loopback) continue;
                    foreach (var ua in ni.GetIPProperties().UnicastAddresses)
                    {
                        if (ua.Address.AddressFamily != AddressFamily.InterNetwork) continue;
                        IPAddress mask;
                        try { mask = ua.IPv4Mask; } catch { mask = null; }
                        if (mask == null || mask.Equals(IPAddress.Any)) mask = IPAddress.Parse("255.255.255.0");
                        result.Add((ua.Address, mask));
                    }
                }
            }
            catch (Exception e) { Debug.LogWarning("[LanDiscovery] Interface scan failed: " + e.Message); }
            return result;
        }

        /// <summary>This phone's LAN IPv4 address, shown in the lobby so the other player can type it if discovery fails.</summary>
        public static string LocalIp()
        {
            foreach (var (ip, _) in LocalAddresses())
            {
                var s = ip.ToString();
                if (!s.StartsWith("127.") && !s.StartsWith("169.254.")) return s;
            }
            try
            {
                using var s = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, 0);
                s.Connect("10.255.255.255", 1);
                return ((IPEndPoint)s.LocalEndPoint).Address.ToString();
            }
            catch { return "unknown"; }
        }
    }
}
