using TMPro;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.UI;

namespace XRMultiplayer
{
    public class QuizSystem : NetworkBehaviour
    {
        public static QuizSystem Instance { get; private set; }

        [Header("Question panel (shown while quiz is open)")]
        [SerializeField] GameObject m_QuizPanel;
        [SerializeField] TMP_Text m_QuestionText;
        [SerializeField] TMP_Text[] m_AnswerLabels;
        [SerializeField] Button[] m_AnswerButtons;

        [Header("Results panel (shown after instructor reveals)")]
        [SerializeField] GameObject m_ResultsPanel;
        [SerializeField] TMP_Text[] m_VoteCountTexts;
        [SerializeField] Image[] m_VoteBars;
        [SerializeField] TMP_Text m_CorrectAnswerText;

        readonly NetworkVariable<FixedString512Bytes> m_Question = new(
            default, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        readonly NetworkVariable<FixedString128Bytes> m_AnswerA = new(
            default, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        readonly NetworkVariable<FixedString128Bytes> m_AnswerB = new(
            default, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        readonly NetworkVariable<FixedString128Bytes> m_AnswerC = new(
            default, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        readonly NetworkVariable<FixedString128Bytes> m_AnswerD = new(
            default, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        readonly NetworkVariable<int> m_VotesA = new(0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        readonly NetworkVariable<int> m_VotesB = new(0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        readonly NetworkVariable<int> m_VotesC = new(0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        readonly NetworkVariable<int> m_VotesD = new(0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        readonly NetworkVariable<int> m_CorrectAnswer = new(
            -1, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        readonly NetworkVariable<bool> m_QuizActive = new(
            false, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        readonly NetworkVariable<bool> m_ResultsVisible = new(
            false, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        int m_LocalVote = -1;

        void Awake() => Instance = this;

        public override void OnNetworkSpawn()
        {
            base.OnNetworkSpawn();
            m_Question.OnValueChanged  += (_, _) => RefreshLabels();
            m_AnswerA.OnValueChanged   += (_, _) => RefreshLabels();
            m_AnswerB.OnValueChanged   += (_, _) => RefreshLabels();
            m_AnswerC.OnValueChanged   += (_, _) => RefreshLabels();
            m_AnswerD.OnValueChanged   += (_, _) => RefreshLabels();
            m_VotesA.OnValueChanged += (_, _) => RefreshVotes();
            m_VotesB.OnValueChanged += (_, _) => RefreshVotes();
            m_VotesC.OnValueChanged += (_, _) => RefreshVotes();
            m_VotesD.OnValueChanged += (_, _) => RefreshVotes();
            m_QuizActive.OnValueChanged += (_, active) =>
            {
                if (m_QuizPanel != null) m_QuizPanel.SetActive(active);
                if (!active) m_LocalVote = -1;
                SetAnswerButtonsInteractable(active);
            };
            m_ResultsVisible.OnValueChanged += (_, visible) =>
            {
                if (m_ResultsPanel != null) m_ResultsPanel.SetActive(visible);
                if (visible) ShowCorrectAnswer();
            };
            if (m_QuizPanel    != null) m_QuizPanel.SetActive(false);
            if (m_ResultsPanel != null) m_ResultsPanel.SetActive(false);
        }

        void RefreshLabels()
        {
            if (m_QuestionText != null) m_QuestionText.text = m_Question.Value.ToString();
            if (m_AnswerLabels != null && m_AnswerLabels.Length >= 4)
            {
                m_AnswerLabels[0].text = $"A: {m_AnswerA.Value}";
                m_AnswerLabels[1].text = $"B: {m_AnswerB.Value}";
                m_AnswerLabels[2].text = $"C: {m_AnswerC.Value}";
                m_AnswerLabels[3].text = $"D: {m_AnswerD.Value}";
            }
        }

        void RefreshVotes()
        {
            int[] counts = { m_VotesA.Value, m_VotesB.Value, m_VotesC.Value, m_VotesD.Value };
            int total = Mathf.Max(1, m_VotesA.Value + m_VotesB.Value + m_VotesC.Value + m_VotesD.Value);
            for (int i = 0; i < 4; i++)
            {
                if (m_VoteCountTexts != null && i < m_VoteCountTexts.Length && m_VoteCountTexts[i] != null)
                    m_VoteCountTexts[i].text = counts[i].ToString();
                if (m_VoteBars != null && i < m_VoteBars.Length && m_VoteBars[i] != null)
                    m_VoteBars[i].fillAmount = (float)counts[i] / total;
            }
        }

        void ShowCorrectAnswer()
        {
            int correct = m_CorrectAnswer.Value;
            if (correct < 0) return;
            string[] labels = { "A", "B", "C", "D" };
            if (m_CorrectAnswerText != null)
                m_CorrectAnswerText.text = $"Correct Answer: {labels[correct]}";
            if (m_LocalVote == correct)
                PlayerHudNotification.Instance.ShowText("Correct!");
            else if (m_LocalVote >= 0)
                PlayerHudNotification.Instance.ShowText($"Incorrect — correct answer was {labels[correct]}");
        }

        void SetAnswerButtonsInteractable(bool interactable)
        {
            if (m_AnswerButtons == null) return;
            foreach (var btn in m_AnswerButtons)
                if (btn != null) btn.interactable = interactable;
        }

        [ServerRpc(RequireOwnership = false)]
        public void OpenQuizServerRpc(
            FixedString512Bytes question,
            FixedString128Bytes a, FixedString128Bytes b,
            FixedString128Bytes c, FixedString128Bytes d,
            int correctIndex,
            ServerRpcParams rpc = default)
        {
            if (!IsInstructor(rpc)) return;
            m_Question.Value      = question;
            m_AnswerA.Value = a; m_AnswerB.Value = b;
            m_AnswerC.Value = c; m_AnswerD.Value = d;
            m_CorrectAnswer.Value = Mathf.Clamp(correctIndex, 0, 3);
            m_VotesA.Value = m_VotesB.Value = m_VotesC.Value = m_VotesD.Value = 0;
            m_ResultsVisible.Value = false;
            m_QuizActive.Value     = true;
        }

        [ServerRpc(RequireOwnership = false)]
        public void RevealAnswersServerRpc(ServerRpcParams rpc = default)
        {
            if (!IsInstructor(rpc) || !m_QuizActive.Value) return;
            m_ResultsVisible.Value = true;
        }

        [ServerRpc(RequireOwnership = false)]
        public void CloseQuizServerRpc(ServerRpcParams rpc = default)
        {
            if (!IsInstructor(rpc)) return;
            m_QuizActive.Value = false;
            m_ResultsVisible.Value = false;
        }

        [ServerRpc(RequireOwnership = false)]
        public void SubmitAnswerServerRpc(int answerIndex, ServerRpcParams rpc = default)
        {
            if (!m_QuizActive.Value || m_ResultsVisible.Value) return;
            switch (answerIndex)
            {
                case 0: m_VotesA.Value++; break;
                case 1: m_VotesB.Value++; break;
                case 2: m_VotesC.Value++; break;
                case 3: m_VotesD.Value++; break;
            }
        }

        public void SubmitAnswer(int index)
        {
            if (m_LocalVote >= 0) return;
            m_LocalVote = index;
            SubmitAnswerServerRpc(index);
            SetAnswerButtonsInteractable(false);
        }

        bool IsInstructor(ServerRpcParams rpc) =>
            rpc.Receive.SenderClientId == ClassroomManager.InstructorClientId;
    }
}
