using CampusRx.Core;
using CampusRx.Player;
using UnityEngine;

namespace CampusRx.Quests
{
    /// <summary>
    /// The floating marker for an InteractAtPlace step. Created and removed at runtime by <see cref="QuestService"/>;
    /// using it (E) completes the step.
    /// </summary>
    public sealed class QuestSpot : Interactable
    {
        QuestService service;
        string questId;
        string promptKey;
        Transform visual;
        float spin, bob, baseY;

        public override string PromptKey => promptKey;
        /// <summary>Quest markers win over a passer-by NPC standing on them.</summary>
        public override float SelectionWeight => 0.2f;

        public void Init(QuestService owner, string id, string prompt, Transform marker, float spinSpeed, float bobAmplitude)
        {
            service = owner; questId = id; promptKey = prompt; visual = marker;
            spin = spinSpeed; bob = bobAmplitude;
            if (visual != null) baseY = visual.localPosition.y;
        }

        public override void Interact(GameSession session)
        {
            if (service != null) service.UseSpot(questId);
        }

        void Update()
        {
            if (visual == null) return;
            visual.Rotate(0f, spin * Time.deltaTime, 0f, Space.World);
            var p = visual.localPosition;
            p.y = baseY + Mathf.Sin(Time.time * 2f) * bob;
            visual.localPosition = p;
        }
    }
}
