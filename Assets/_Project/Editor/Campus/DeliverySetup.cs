using CampusRx.Errands;
using UnityEditor;
using UnityEngine;

namespace CampusRx.Editor.Campus
{
    /// <summary>送外卖: rack by the gate, drop points at each dorm entrance, bag on the player's back.</summary>
    internal static class DeliverySetup
    {
        const string ConfigPath = GreyboxKit.Root + "/Data/Errands/DeliveryConfig.asset";

        public static void Build(CampusGameplayBuilder.Context ctx, CampusGameplayBuilder.Result systems)
        {
            var config = GreyboxKit.LoadOrCreate<DeliveryConfig>(ConfigPath);
            var phone = systems.systems.GetComponent<CampusRx.Phone.PhoneService>();
            if (ctx.gateRoot == null || phone == null) return;

            var shelfMat = GreyboxKit.LoadOrCreateMaterial("M_Delivery_Rack", new Color(0.95f, 0.75f, 0.2f));
            var rackRoot = new GameObject("外卖架").transform;
            rackRoot.SetParent(ctx.campusRoot);
            rackRoot.SetPositionAndRotation(ctx.gateRoot.TransformPoint(new Vector3(6f, 0f, 4f)), ctx.gateRoot.rotation);
            GreyboxKit.LocalBlock(rackRoot, "Shelf", new Vector3(0f, 0.75f, 0f), new Vector3(2.4f, 1.5f, 0.6f), shelfMat);
            for (int i = 0; i < 4; i++)
                GreyboxKit.LocalBlock(rackRoot, "Bag", new Vector3(-0.8f + i * 0.5f, 1.62f, 0f), new Vector3(0.35f, 0.25f, 0.3f), shelfMat, collider: false);

            var bag = GreyboxKit.LocalBlock(ctx.player.transform, "Delivery_Bag", new Vector3(0f, 1.15f, -0.35f), new Vector3(0.45f, 0.45f, 0.3f), shelfMat, collider: false);

            var service = systems.systems.AddComponent<DeliveryService>();
            service.Configure(systems.session, phone, config, rackRoot, bag);
            EditorUtility.SetDirty(service);
            var rack = rackRoot.gameObject.AddComponent<DeliveryRack>();
            rack.Configure(service);
            EditorUtility.SetDirty(rack);

            foreach (var id in config.targetPlaceIds)
            {
                if (!systems.places.TryGetValue(id, out var place)) continue;
                var drop = new GameObject($"DeliveryDrop_{id}");
                drop.transform.SetParent(place.transform, false);
                drop.transform.position = place.Entrance;
                var dp = drop.AddComponent<DeliveryDropPoint>();
                dp.Configure(service, id);
                EditorUtility.SetDirty(dp);
            }
        }
    }
}
