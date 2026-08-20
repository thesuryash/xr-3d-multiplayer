using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

namespace XRMultiplayer
{
    /// <summary>
    /// Whiteboard where all players' strokes are broadcast to every client in real time.
    /// Instructor can clear the board. Color is per-player (uses their avatar color).
    /// </summary>
    public class NetworkedDrawingBoard : NetworkBehaviour
    {
        [SerializeField] LineRenderer m_LineRendererPrefab;
        [SerializeField] Transform m_StrokeParent;
        [SerializeField] float m_LineWidth = 0.004f;

        readonly Dictionary<ulong, LineRenderer> m_ActiveStrokes = new();
        readonly List<GameObject> m_AllStrokes = new();

        [ServerRpc(RequireOwnership = false)]
        public void ClearBoardServerRpc(ServerRpcParams rpc = default)
        {
            if (rpc.Receive.SenderClientId != ClassroomManager.InstructorClientId) return;
            ClearBoardClientRpc();
        }

        [ClientRpc]
        void ClearBoardClientRpc()
        {
            foreach (var go in m_AllStrokes)
                if (go != null) Destroy(go);
            m_AllStrokes.Clear();
            m_ActiveStrokes.Clear();
        }

        public void BeginStroke(Vector3 worldPosition)
        {
            Color32 col = GetLocalColor();
            BeginStrokeServerRpc(col.r, col.g, col.b, worldPosition);
        }

        public void AddPoint(Vector3 worldPosition) => AddStrokePointServerRpc(worldPosition);
        public void EndStroke() => EndStrokeServerRpc();

        [ServerRpc(RequireOwnership = false)]
        void BeginStrokeServerRpc(byte r, byte g, byte b, Vector3 position, ServerRpcParams rpc = default)
        {
            BeginStrokeClientRpc(rpc.Receive.SenderClientId, r, g, b, position);
        }

        [ClientRpc]
        void BeginStrokeClientRpc(ulong drawerId, byte r, byte g, byte b, Vector3 position)
        {
            var lr = Instantiate(m_LineRendererPrefab, m_StrokeParent);
            Color color = new Color32(r, g, b, 255);
            lr.startWidth = lr.endWidth = m_LineWidth;
            lr.startColor = lr.endColor = color;
            lr.positionCount = 1;
            lr.SetPosition(0, position);
            lr.useWorldSpace = true;
            if (m_ActiveStrokes.TryGetValue(drawerId, out var old) && old != null)
                m_ActiveStrokes.Remove(drawerId);
            m_ActiveStrokes[drawerId] = lr;
            m_AllStrokes.Add(lr.gameObject);
        }

        [ServerRpc(RequireOwnership = false)]
        void AddStrokePointServerRpc(Vector3 position, ServerRpcParams rpc = default)
        {
            AddStrokePointClientRpc(rpc.Receive.SenderClientId, position);
        }

        [ClientRpc]
        void AddStrokePointClientRpc(ulong drawerId, Vector3 position)
        {
            if (!m_ActiveStrokes.TryGetValue(drawerId, out var lr) || lr == null) return;
            lr.positionCount++;
            lr.SetPosition(lr.positionCount - 1, position);
        }

        [ServerRpc(RequireOwnership = false)]
        void EndStrokeServerRpc(ServerRpcParams rpc = default)
        {
            EndStrokeClientRpc(rpc.Receive.SenderClientId);
        }

        [ClientRpc]
        void EndStrokeClientRpc(ulong drawerId) => m_ActiveStrokes.Remove(drawerId);

        Color32 GetLocalColor()
        {
            if (XRINetworkPlayer.LocalPlayer != null)
            {
                Color c = XRINetworkPlayer.LocalPlayer.playerColor;
                return new Color32((byte)(c.r * 255), (byte)(c.g * 255), (byte)(c.b * 255), 255);
            }
            Color lc = XRINetworkGameManager.LocalPlayerColor.Value;
            return new Color32((byte)(lc.r * 255), (byte)(lc.g * 255), (byte)(lc.b * 255), 255);
        }
    }
}
