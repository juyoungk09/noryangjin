using System.Collections.Generic;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Noryangjin.Network
{
    public static class NetSession
    {
        public const ushort Port = 7777;
        public const string MenuScene = "Menu";
        public const string GameScene = "Game";
        public const string LobbyScene = "Lobby";
        public const int MaxPlayers = 2;

        public static string LastMessage { get; set; }

        private static readonly HashSet<GameObject> Registered = new();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Registered.Clear();
            LastMessage = null;
        }

        public static NetworkManager Manager => NetworkManager.Singleton;
        public static bool IsNetworked => Manager != null && Manager.IsListening;
        public static bool IsServer => IsNetworked && Manager.IsServer;
        public static bool IsAuthority => !IsNetworked || Manager.IsServer;
        public static bool IsClientOnly => IsNetworked && !Manager.IsServer;
        public static int LocalTeam => !IsNetworked ? -1 : Manager.IsServer ? 0 : 1;
        public static int ConnectedPlayers => IsServer ? Manager.ConnectedClientsIds.Count : 0;

        private static bool InGame => SceneManager.GetActiveScene().name != MenuScene;

        public static NetworkManager EnsureManager(IEnumerable<GameObject> networkPrefabs)
        {
            if (Manager == null)
            {
                var go = new GameObject("NetworkManager");
                go.SetActive(false);
                var transport = go.AddComponent<UnityTransport>();
                transport.ConnectTimeoutMS = 1000;
                transport.MaxConnectAttempts = 8;
                var nm = go.AddComponent<NetworkManager>();
                nm.NetworkConfig = new NetworkConfig
                {
                    NetworkTransport = transport,
                    ConnectionApproval = true,
                    EnableSceneManagement = true,
                };
                go.AddComponent<NetSessionRunner>();
                go.SetActive(true);

                nm.ConnectionApprovalCallback = Approve;
                nm.OnClientDisconnectCallback += OnClientDisconnected;
            }

            if (networkPrefabs != null && !Manager.IsListening)
                foreach (GameObject prefab in networkPrefabs)
                    if (prefab != null && Registered.Add(prefab)) Manager.AddNetworkPrefab(prefab);

            return Manager;
        }

        public static bool StartHost()
        {
            LastMessage = null;
            var transport = (UnityTransport)Manager.NetworkConfig.NetworkTransport;
            transport.SetConnectionData("127.0.0.1", Port, "0.0.0.0");
            return Manager.StartHost();
        }

        public static bool StartClient(string address)
        {
            LastMessage = null;
            var transport = (UnityTransport)Manager.NetworkConfig.NetworkTransport;
            transport.SetConnectionData(address.Trim(), Port);
            return Manager.StartClient();
        }

        public static void StartLobby()
        {
            if (!IsServer) return;
            Manager.SceneManager.LoadScene(LobbyScene, LoadSceneMode.Single);
        }

        public static void Leave()
        {
            if (Manager != null && Manager.IsListening) Manager.Shutdown();
        }

        public static void ReturnToMenu(string message)
        {
            LastMessage = message;
            Leave();
            SceneManager.LoadScene(MenuScene);
        }

        private static void Approve(NetworkManager.ConnectionApprovalRequest request,
                                    NetworkManager.ConnectionApprovalResponse response)
        {
            bool full = Manager.ConnectedClientsIds.Count >= MaxPlayers;
            response.Approved = !full && !InGame;
            response.CreatePlayerObject = false;
            response.Pending = false;
            if (!response.Approved) response.Reason = full ? "방이 꽉 찼음" : "이미 게임 중";
        }

        private static void OnClientDisconnected(ulong clientId)
        {
            if (Manager == null) return;

            if (Manager.IsServer)
            {
                if (clientId != NetworkManager.ServerClientId && InGame)
                    NetSessionRunner.RequestReturn("상대가 나갔음");
                return;
            }

            string reason = string.IsNullOrEmpty(Manager.DisconnectReason) ? "" : $" ({Manager.DisconnectReason})";
            if (InGame) NetSessionRunner.RequestReturn("방장이랑 연결 끊김" + reason);
            else NetSessionRunner.RequestLeave("접속 실패" + reason);
        }

        public static List<string> LocalIPv4()
        {
            var result = new List<string>();
            try
            {
                foreach (NetworkInterface ni in NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (ni.OperationalStatus != OperationalStatus.Up) continue;
                    if (ni.NetworkInterfaceType == NetworkInterfaceType.Loopback) continue;
                    foreach (UnicastIPAddressInformation ua in ni.GetIPProperties().UnicastAddresses)
                    {
                        if (ua.Address.AddressFamily != AddressFamily.InterNetwork) continue;
                        string ip = ua.Address.ToString();
                        if (ip.StartsWith("169.254.")) continue;
                        if (!result.Contains(ip)) result.Add(ip);
                    }
                }
            }
            catch (System.Exception e)
            {
                Debug.LogWarning("[NetSession] IP 못 읽음: " + e.Message);
            }

            result.Sort((a, b) => Priority(a).CompareTo(Priority(b)));
            return result;
        }

        private static int Priority(string ip) =>
            ip.StartsWith("192.168.") ? 0 : ip.StartsWith("10.") ? 1 : ip.StartsWith("172.") ? 2 : 3;
    }
}
