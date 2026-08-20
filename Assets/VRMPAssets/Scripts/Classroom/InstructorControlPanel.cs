using Unity.Collections;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Teleportation;

namespace XRMultiplayer
{
    /// <summary>
    /// Aggregates all instructor controls. Wire to a world-space hand-menu prefab.
    /// The instructor-only panel is automatically hidden from students.
    /// </summary>
    public class InstructorControlPanel : NetworkBehaviour
    {
        [Header("Visibility")]
        [SerializeField] GameObject m_InstructorOnlyPanel;

        [Header("Scene references")]
        [SerializeField] NetworkedDrawingBoard m_DrawingBoard;
        [SerializeField] PresentationBoard m_PresentationBoard;
        [SerializeField] HandRaiseSystem m_HandRaiseSystem;

        [Tooltip("Where students are teleported when Focus Attention is triggered")]
        [SerializeField] Transform m_FocusPoint;

        void Start()
        {
            ClassroomManager.OnInstructorChanged += RefreshVisibility;
            RefreshVisibility(ClassroomManager.InstructorClientId);
        }

        void OnDestroy() => ClassroomManager.OnInstructorChanged -= RefreshVisibility;

        void RefreshVisibility(ulong _)
        {
            if (m_InstructorOnlyPanel != null)
                m_InstructorOnlyPanel.SetActive(ClassroomManager.LocalPlayerIsInstructor);
        }

        public void StartSession() { if (ClassroomManager.LocalPlayerIsInstructor) ClassroomManager.Instance.StartSessionServerRpc(); }
        public void CallBreak()    { if (ClassroomManager.LocalPlayerIsInstructor) ClassroomManager.Instance.SetBreakServerRpc(true); }
        public void ResumeSession(){ if (ClassroomManager.LocalPlayerIsInstructor) ClassroomManager.Instance.SetBreakServerRpc(false); }
        public void EndSession()   { if (ClassroomManager.LocalPlayerIsInstructor) ClassroomManager.Instance.EndSessionServerRpc(); }

        public void FocusAllStudents()
        {
            if (!ClassroomManager.LocalPlayerIsInstructor || m_FocusPoint == null) return;
            FocusAllStudentsServerRpc(m_FocusPoint.position, m_FocusPoint.rotation);
        }

        [ServerRpc(RequireOwnership = false)]
        void FocusAllStudentsServerRpc(Vector3 pos, Quaternion rot, ServerRpcParams rpc = default)
        {
            if (rpc.Receive.SenderClientId != ClassroomManager.InstructorClientId) return;
            FocusAllStudentsClientRpc(pos, rot);
        }

        [ClientRpc]
        void FocusAllStudentsClientRpc(Vector3 pos, Quaternion rot)
        {
            if (ClassroomManager.LocalPlayerIsInstructor) return;
            var provider = FindFirstObjectByType<TeleportationProvider>();
            if (provider == null) return;
            provider.QueueTeleportRequest(new TeleportRequest
            {
                destinationPosition = pos,
                destinationRotation = rot,
                matchOrientation    = MatchOrientation.TargetUpAndForward
            });
            PlayerHudNotification.Instance.ShowText("Instructor is directing attention.");
        }

        public void FreezeInteractions()   { if (ClassroomManager.LocalPlayerIsInstructor) ClassroomManager.Instance.SetInteractionsFrozenServerRpc(true); }
        public void UnfreezeInteractions() { if (ClassroomManager.LocalPlayerIsInstructor) ClassroomManager.Instance.SetInteractionsFrozenServerRpc(false); }
        public void ClearWhiteboard()      { if (ClassroomManager.LocalPlayerIsInstructor) m_DrawingBoard?.ClearBoardServerRpc(); }
        public void NextSlide()            => m_PresentationBoard?.NextSlide();
        public void PreviousSlide()        => m_PresentationBoard?.PreviousSlide();
        public void CallOnStudent(ulong id)=> m_HandRaiseSystem?.CallOnStudentServerRpc(id);
        public void ClearAllHands()        => m_HandRaiseSystem?.ClearAllHandsServerRpc();

        public void BroadcastAnnouncement(string message)
        {
            if (!ClassroomManager.LocalPlayerIsInstructor || string.IsNullOrWhiteSpace(message)) return;
            BroadcastAnnouncementServerRpc(new FixedString512Bytes(message));
        }

        [ServerRpc(RequireOwnership = false)]
        void BroadcastAnnouncementServerRpc(FixedString512Bytes message, ServerRpcParams rpc = default)
        {
            if (rpc.Receive.SenderClientId != ClassroomManager.InstructorClientId) return;
            BroadcastAnnouncementClientRpc(message);
        }

        [ClientRpc]
        void BroadcastAnnouncementClientRpc(FixedString512Bytes message)
        {
            PlayerHudNotification.Instance.ShowText($"Instructor: {message}");
        }
    }
}
