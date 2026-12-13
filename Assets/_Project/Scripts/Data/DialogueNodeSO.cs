using System;
using System.Collections.Generic;
using UnityEngine;

namespace GameMarketSim.Data
{
    /// <summary>
    /// Single player response option in an evening smartphone chat with Jessica.
    /// </summary>
    [Serializable]
    public struct DialogueChoice
    {
        [SerializeField, TextArea(2, 4)] private string replyText;
        [SerializeField, TextArea(2, 4)] private string followUpText;
        [SerializeField] private int relationshipDelta;
        [SerializeField] private int ethicsDelta;

        public DialogueChoice(string replyText, string followUpText, int relationshipDelta, int ethicsDelta = 0)
        {
            this.replyText = replyText;
            this.followUpText = followUpText;
            this.relationshipDelta = relationshipDelta;
            this.ethicsDelta = ethicsDelta;
        }

        public string ReplyText => replyText;
        public string FollowUpText => followUpText;
        public int RelationshipDelta => relationshipDelta;
        public int EthicsDelta => ethicsDelta;
    }

    /// <summary>
    /// Immutable template for an evening chat message from Jessica tied to a specific milestone.
    /// Supports voice messages with transcription, kitten Pianka photo attachments, and cold mood overrides.
    /// </summary>
    [CreateAssetMenu(fileName = "DialogueNode", menuName = "Game Market Simulator/Dialogue Node")]
    public sealed class DialogueNodeSO : ScriptableObject
    {
        [SerializeField] private string id;
        [SerializeField] private int milestoneIndex;
        [SerializeField] private string senderName = "Jessica";
        [SerializeField] private Sprite senderAvatar;
        [SerializeField, TextArea(3, 6)] private string messageText;

        [Header("Rich Chat Attachments")]
        [SerializeField] private bool hasVoiceMessage;
        [SerializeField] private string voiceDurationLabel = "0:18";
        [SerializeField, TextArea(2, 5)] private string voiceTranscript;
        [SerializeField] private AudioClip voiceMessageClip;
        [SerializeField] private Sprite attachmentPhoto;
        [SerializeField, TextArea(1, 3)] private string attachmentCaption;

        [Header("Conditional Tone Overrides")]
        [SerializeField, TextArea(2, 4)] private string coldMessageOverride;

        [Header("Player Replies")]
        [SerializeField] private DialogueChoice[] choices = new DialogueChoice[2];

        public string Id => id;
        public int MilestoneIndex => milestoneIndex;
        public string SenderName => senderName;
        public Sprite SenderAvatar => senderAvatar;
        public string MessageText => messageText;
        public bool HasVoiceMessage => hasVoiceMessage;
        public string VoiceDurationLabel => voiceDurationLabel;
        public string VoiceTranscript => voiceTranscript;
        public AudioClip VoiceMessageClip => voiceMessageClip;
        public Sprite AttachmentPhoto => attachmentPhoto;
        public string AttachmentCaption => attachmentCaption;
        public string ColdMessageOverride => coldMessageOverride;
        public IReadOnlyList<DialogueChoice> Choices => choices;
    }
}
