using CampusRx.Core;
using CampusRx.Player;
using UnityEngine;

namespace CampusRx.Exploration
{
    /// <summary>A pickup in the world (百草笺残页, 药草标本): a small glowing object; E collects it and it disappears.</summary>
    public sealed class Collectible : Interactable
    {
        [SerializeField] CollectibleService service;
        [SerializeField] string setId;
        [SerializeField] string entryId;
        [Tooltip("The spinning / bobbing visual (hidden once found).")]
        [SerializeField] Transform visual;

        float baseY;

        public string SetId => setId;
        public string EntryId => entryId;
        public bool Found => service != null && service.Has(setId, entryId);
        public override string PromptKey => "collect.prompt." + setId;
        public override bool IsAvailable(GameSession session) => !Found;

        protected override void OnEnable()
        {
            base.OnEnable();
            if (visual != null) baseY = visual.localPosition.y;
            if (service != null) service.Changed += Sync;
            Sync();
        }

        protected override void OnDisable()
        {
            base.OnDisable();
            if (service != null) service.Changed -= Sync;
        }

        public override void Interact(GameSession session)
        {
            if (service != null && service.Collect(setId, entryId)) Sync();
        }

        void Sync()
        {
            if (visual != null) visual.gameObject.SetActive(!Found);
        }

        void Update()
        {
            if (visual == null || !visual.gameObject.activeSelf || service == null || service.Config == null) return;
            var c = service.Config;
            visual.Rotate(0f, c.spinDegreesPerSecond * Time.deltaTime, 0f, Space.World);
            var p = visual.localPosition;
            p.y = baseY + Mathf.Sin(Time.time * 2.2f + transform.position.x) * c.bobAmplitude;
            visual.localPosition = p;
        }

#if UNITY_EDITOR
        public void Configure(CollectibleService owner, string set, string id, Transform glow)
        {
            service = owner; setId = set; entryId = id; visual = glow;
        }
#endif
    }
}
