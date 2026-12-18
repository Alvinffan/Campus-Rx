using CampusRx.Core;
using CampusRx.Player;
using UnityEngine;

namespace CampusRx.Shop
{
    /// <summary>The 校园超市 service window: E opens the shop list while it is open.</summary>
    public sealed class ShopCounter : Interactable
    {
        [SerializeField] ShopService shop;
        [SerializeField] CampusRx.UI.ShopView view;

        public override string PromptKey => "interact.shop";

        public override void Interact(GameSession session)
        {
            if (shop == null || view == null || session == null || session.Clock == null) return;
            var c = shop.Config;
            if (c != null && !c.IsOpenAt(session.Clock.Now.MinuteOfDay))
            {
                session.Toast("shop.closed", c.open.hour, c.open.minute, c.close.hour, c.close.minute);
                return;
            }
            view.Open(shop);
        }

#if UNITY_EDITOR
        public void Configure(ShopService service, CampusRx.UI.ShopView shopView) { shop = service; view = shopView; }
#endif
    }
}
