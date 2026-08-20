using System;
using System.Text;
using TMPro;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

namespace XRMultiplayer
{
    /// <summary>
    /// Server-side attendance log. Tracks every player's name and join time.
    /// Displays a live roster via TMP_Text; synced to all clients via NetworkList.
    /// </summary>
    public class AttendanceTracker : NetworkBehaviour
    {
        struct AttendanceRecord : INetworkSerializable, IEquatable<AttendanceRecord>
        {
            public ulong ClientId;
            public FixedString64Bytes PlayerName;
            public float JoinTime;

            public void NetworkSerialize<T>(BufferSerializer<T> s) where T : IReaderWriter
            {
                s.SerializeValue(ref ClientId);
                s.SerializeValue(ref PlayerName);
                s.SerializeValue(ref JoinTime);
            }

            public bool Equals(AttendanceRecord other) => ClientId == other.ClientId;
        }

        [SerializeField] TMP_Text m_RosterText;
        [SerializeField] GameObject m_AttendancePanel;

        NetworkList<AttendanceRecord> m_Records;
        float m_SessionStartTime;

        void Awake() => m_Records = new NetworkList<AttendanceRecord>();

        public override void OnNetworkSpawn()
        {
            base.OnNetworkSpawn();
            m_Records.OnListChanged += _ => RefreshDisplay();
            if (IsServer)
            {
                m_SessionStartTime = Time.realtimeSinceStartup;
                NetworkManager.Singleton.OnClientConnectedCallback  += OnClientConnected;
                NetworkManager.Singleton.OnClientDisconnectCallback += OnClientDisconnected;
                OnClientConnected(NetworkManager.Singleton.LocalClientId);
            }
            RefreshDisplay();
        }

        public override void OnNetworkDespawn()
        {
            base.OnNetworkDespawn();
            if (IsServer)
            {
                NetworkManager.Singleton.OnClientConnectedCallback  -= OnClientConnected;
                NetworkManager.Singleton.OnClientDisconnectCallback -= OnClientDisconnected;
            }
        }

        void OnClientConnected(ulong clientId) => StartCoroutine(RegisterAfterDelay(clientId));

        System.Collections.IEnumerator RegisterAfterDelay(ulong clientId)
        {
            yield return null;
            string name = "Unknown";
            if (XRINetworkGameManager.Instance != null &&
                XRINetworkGameManager.Instance.GetPlayerByID(clientId, out var player))
                name = player.playerName;
            foreach (var r in m_Records)
                if (r.ClientId == clientId) yield break;
            m_Records.Add(new AttendanceRecord
            {
                ClientId   = clientId,
                PlayerName = new FixedString64Bytes(name),
                JoinTime   = Time.realtimeSinceStartup - m_SessionStartTime
            });
        }

        void OnClientDisconnected(ulong clientId)
        {
            for (int i = 0; i < m_Records.Count; i++)
                if (m_Records[i].ClientId == clientId) { m_Records.RemoveAt(i); break; }
        }

        void RefreshDisplay()
        {
            if (m_RosterText == null) return;
            var sb = new StringBuilder();
            sb.AppendLine("<b>Attendance</b>");
            foreach (var rec in m_Records)
            {
                string role = rec.ClientId == ClassroomManager.InstructorClientId
                    ? " <color=#FFD700>(Instructor)</color>" : "";
                sb.AppendLine($"{rec.PlayerName}{role}  +{TimeSpan.FromSeconds(rec.JoinTime):mm\\:ss}");
            }
            sb.AppendLine($"\n<b>Total:</b> {m_Records.Count}");
            m_RosterText.text = sb.ToString();
        }

        public void TogglePanel()
        {
            if (m_AttendancePanel != null)
                m_AttendancePanel.SetActive(!m_AttendancePanel.activeSelf);
        }
    }
}
