using TMPro;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.UI;

namespace XRMultiplayer
{
    /// <summary>
    /// In-world presentation board driven by a <see cref="LessonPlan"/>. Only the instructor
    /// can advance slides; all connected clients see the current slide in real time.
    /// Attach to a world-space canvas panel and wire up the TMP/Image references.
    /// </summary>
    public class PresentationBoard : NetworkBehaviour
    {
        [SerializeField] LessonPlan m_LessonPlan;

        [Header("UI References")]
        [SerializeField] TMP_Text m_LessonTitleText;
        [SerializeField] TMP_Text m_SlideTitleText;
        [SerializeField] TMP_Text m_SlideBodyText;
        [SerializeField] TMP_Text m_SlideCounterText;  // "3 / 12"
        [SerializeField] RawImage m_SlideImage;        // hidden when no image

        readonly NetworkVariable<int> m_CurrentSlide = new(
            0,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server);

        public int CurrentSlideIndex => m_CurrentSlide.Value;
        public int SlideCount => m_LessonPlan != null ? m_LessonPlan.SlideCount : 0;

        public override void OnNetworkSpawn()
        {
            base.OnNetworkSpawn();

            m_CurrentSlide.OnValueChanged += (_, next) => DisplaySlide(next);

            if (m_LessonPlan != null && m_LessonTitleText != null)
                m_LessonTitleText.text = m_LessonPlan.lessonTitle;

            DisplaySlide(m_CurrentSlide.Value);
        }

        void DisplaySlide(int index)
        {
            if (m_LessonPlan == null || m_LessonPlan.SlideCount == 0) return;

            index = Mathf.Clamp(index, 0, m_LessonPlan.SlideCount - 1);

            if (!m_LessonPlan.TryGetSlide(index, out var slide)) return;

            if (m_SlideTitleText != null) m_SlideTitleText.text = slide.title;
            if (m_SlideBodyText != null)  m_SlideBodyText.text  = slide.body;
            if (m_SlideCounterText != null)
                m_SlideCounterText.text = $"{index + 1} / {m_LessonPlan.SlideCount}";

            if (m_SlideImage != null)
            {
                bool hasImage = slide.image != null;
                m_SlideImage.gameObject.SetActive(hasImage);
                if (hasImage) m_SlideImage.texture = slide.image;
            }
        }

        // ── Instructor RPCs ─────────────────────────────────────────────

        [ServerRpc(RequireOwnership = false)]
        public void NextSlideServerRpc(ServerRpcParams rpc = default)
        {
            if (!IsInstructor(rpc) || m_LessonPlan == null) return;
            m_CurrentSlide.Value = Mathf.Min(m_CurrentSlide.Value + 1, m_LessonPlan.SlideCount - 1);
        }

        [ServerRpc(RequireOwnership = false)]
        public void PreviousSlideServerRpc(ServerRpcParams rpc = default)
        {
            if (!IsInstructor(rpc)) return;
            m_CurrentSlide.Value = Mathf.Max(m_CurrentSlide.Value - 1, 0);
        }

        [ServerRpc(RequireOwnership = false)]
        public void GoToSlideServerRpc(int index, ServerRpcParams rpc = default)
        {
            if (!IsInstructor(rpc) || m_LessonPlan == null) return;
            m_CurrentSlide.Value = Mathf.Clamp(index, 0, m_LessonPlan.SlideCount - 1);
        }

        // ── Public wrappers for UI buttons ────────────────────────────────────

        public void NextSlide()     => NextSlideServerRpc();
        public void PreviousSlide() => PreviousSlideServerRpc();

        // ── Helper ──────────────────────────────────────────────────────

        bool IsInstructor(ServerRpcParams rpc) =>
            rpc.Receive.SenderClientId == ClassroomManager.InstructorClientId;
    }
}
