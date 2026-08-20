using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;

namespace XRMultiplayer
{
    /// <summary>
    /// Disables/enables local XR interactors when the instructor freezes interactions.
    /// Attach once to the XR Origin. Instructor is never affected.
    /// </summary>
    public class InteractionFreezeHandler : MonoBehaviour
    {
        [Tooltip("Leave empty to auto-find all XRBaseInteractor components on Start.")]
        [SerializeField] XRBaseInteractor[] m_Interactors;

        void Start()
        {
            if (m_Interactors == null || m_Interactors.Length == 0)
                m_Interactors = FindObjectsByType<XRBaseInteractor>(FindObjectsSortMode.None);

            ClassroomManager.OnInteractionsFrozenChanged += OnFrozenChanged;

            if (ClassroomManager.Instance != null)
                OnFrozenChanged(ClassroomManager.Instance.AreInteractionsFrozen());
        }

        void OnDestroy() => ClassroomManager.OnInteractionsFrozenChanged -= OnFrozenChanged;

        void OnFrozenChanged(bool frozen)
        {
            if (ClassroomManager.LocalPlayerIsInstructor) return;
            foreach (var interactor in m_Interactors)
                if (interactor != null) interactor.enabled = !frozen;
            if (frozen)
                PlayerHudNotification.Instance?.ShowText("Interactions paused by instructor.");
            else
                PlayerHudNotification.Instance?.ShowText("Interactions resumed.");
        }
    }
}
