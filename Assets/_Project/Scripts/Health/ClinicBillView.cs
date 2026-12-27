using System.Collections.Generic;
using CampusRx.Core;
using CampusRx.UI;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace CampusRx.Health
{
    /// <summary>
    /// The clinic's paper receipt (门诊收费票据): itemised charges, 合计, minus 医保统筹 and the school's 学生医疗补助,
    /// then 个人支付 in large type, the doctor's advice and a line about the school looking after its students.
    /// Enter / Esc / A / B closes it. Input is locked while it is up.
    /// </summary>
    public sealed class ClinicBillView : MonoBehaviour
    {
        [SerializeField] GameSession session;
        [SerializeField] HudStyle style;
        [SerializeField] InputActionAsset inputActions;

        const int MaxLines = 8;
        const float W = 620f, Row = 34f;
        static readonly Color Paper = new Color(0.98f, 0.97f, 0.93f, 1f), Ink = new Color(0.16f, 0.17f, 0.2f),
            Muted = new Color(0.45f, 0.46f, 0.48f), Red = new Color(0.74f, 0.16f, 0.16f), Green = new Color(0.12f, 0.5f, 0.3f);

        InputAction submit, cancel;
        Font font;
        bool ownsFont, open;
        int openedFrame;
        GameObject root;
        RectTransform panel;
        Text title, sub, totalName, totalValue, insName, insValue, subName, subValue, payName, payValue, doctor, care, hint, leave;
        readonly List<Text> names = new List<Text>(), prices = new List<Text>();
        Image rule1, rule2;
        ClinicBill bill;

        public bool IsOpen => open;

        void Awake()
        {
            if (session == null || style == null || inputActions == null) { enabled = false; return; }
            submit = inputActions.FindAction("UI/Submit", throwIfNotFound: false);
            cancel = inputActions.FindAction("UI/Cancel", throwIfNotFound: false);
            Build();
            root.SetActive(false);
        }

        void OnEnable() => Loc.LanguageChanged += Refresh;
        void OnDisable() => Loc.LanguageChanged -= Refresh;
        void OnDestroy() { if (ownsFont && font != null) Destroy(font); }

        public void Show(ClinicBill b)
        {
            if (b == null || root == null) return;
            bill = b;
            open = true;
            openedFrame = Time.frameCount;
            root.SetActive(true);
            session.SetUiOpen(true);
            submit?.Enable();
            cancel?.Enable();
            Refresh();
        }

        public void Close()
        {
            if (!open) return;
            open = false;
            root.SetActive(false);
            session.SetUiOpen(false);
            session.Toast("health.paid", bill != null ? bill.personal : 0);
        }

        void Update()
        {
            if (!open || Time.frameCount == openedFrame) return;
            if ((submit != null && submit.WasPressedThisFrame()) || (cancel != null && cancel.WasPressedThisFrame())) Close();
        }

        static string Yuan(float v) => "¥" + v.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture);

        void Refresh()
        {
            if (!open || bill == null) return;
            title.text = Loc.Get("health.bill.title");
            sub.text = Loc.Get("health.bill.sub", Loc.Get(bill.illnessKey), Loc.Get("weekday." + (int)bill.time.Weekday),
                bill.time.Hour.ToString("00") + ":" + bill.time.Minute.ToString("00"));
            float y = -132f;
            for (int i = 0; i < MaxLines; i++)
            {
                bool has = i < bill.lines.Count;
                names[i].gameObject.SetActive(has);
                prices[i].gameObject.SetActive(has);
                if (!has) continue;
                names[i].text = Loc.Get(bill.lines[i].nameKey);
                prices[i].text = Yuan(bill.lines[i].price);
                Place(names[i], y); Place(prices[i], y);
                y -= Row;
            }
            y -= 8f;
            rule1.rectTransform.anchoredPosition = new Vector2(0f, y + 10f);
            totalName.text = Loc.Get("health.bill.total"); totalValue.text = Yuan(bill.total);
            Place(totalName, y); Place(totalValue, y); y -= Row;
            insName.text = Loc.Get("health.bill.insurance", Mathf.RoundToInt(bill.total > 0f ? bill.insurance / bill.total * 100f : 0f));
            insValue.text = "−" + Yuan(bill.insurance);
            Place(insName, y); Place(insValue, y); y -= Row;
            subName.text = Loc.Get("health.bill.subsidy"); subValue.text = "−" + Yuan(bill.subsidy);
            Place(subName, y); Place(subValue, y); y -= Row + 6f;
            rule2.rectTransform.anchoredPosition = new Vector2(0f, y + 12f);
            payName.text = Loc.Get("health.bill.personal"); payValue.text = Yuan(bill.personal);
            Place(payName, y - 8f); Place(payValue, y - 8f); y -= Row + 30f;
            doctor.text = string.IsNullOrEmpty(bill.doctorKey) ? "" : Loc.Get(bill.doctorKey);
            Place(doctor, y - 10f); y -= 70f;
            if (bill.leaveDays > 0)
            {
                string Wd(int d) => Loc.Get("weekday." + (int)new GameTime(d, 0).Weekday);
                string range = bill.leaveFrom == bill.leaveTo ? Wd(bill.leaveFrom) : Loc.Get("leave.range", Wd(bill.leaveFrom), Wd(bill.leaveTo));
                leave.text = Loc.Get("leave.bill", bill.leaveDays, range);
            }
            else leave.text = Loc.Get("leave.bill_none");
            Place(leave, y + 4f); y -= 62f;
            care.text = Loc.Get("health.bill.care");
            Place(care, y); y -= 50f;
            hint.text = Loc.Get("health.bill.keys");
            Place(hint, y); y -= 40f;
            panel.sizeDelta = new Vector2(W, -y);
        }

        static void Place(Text t, float y) => t.rectTransform.anchoredPosition = new Vector2(t.rectTransform.anchoredPosition.x, y);

        Text Label(string n, int size, Color c, TextAnchor a, float x, float width)
        {
            var t = UiBuild.CreateText(n, panel, font, size, c, a, null);
            t.rectTransform.anchorMin = t.rectTransform.anchorMax = new Vector2(0.5f, 1f);
            t.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            t.rectTransform.sizeDelta = new Vector2(width, size + 14f);
            t.rectTransform.anchoredPosition = new Vector2(x, 0f);
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            return t;
        }

        void Build()
        {
            font = UiFont.Create(style.fontNames, style.fontBaseSize, out ownsFont);
            var canvasRt = UiBuild.CreateRect("ClinicBillCanvas", transform);
            root = canvasRt.gameObject;
            var canvas = root.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 260;
            var scaler = root.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = style.referenceResolution;
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = style.matchWidthOrHeight;
            var dim = UiBuild.CreateImage("Dim", canvasRt, new Color(0f, 0f, 0f, 0.45f));
            UiBuild.Stretch(dim.rectTransform);
            var p = UiBuild.CreateImage("Receipt", canvasRt, Paper);
            panel = p.rectTransform;
            UiBuild.Place(panel, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(W, 700f));
            var band = UiBuild.CreateImage("Band", panel, Green);
            band.rectTransform.anchorMin = new Vector2(0f, 1f); band.rectTransform.anchorMax = new Vector2(1f, 1f);
            band.rectTransform.pivot = new Vector2(0.5f, 1f);
            band.rectTransform.sizeDelta = new Vector2(0f, 10f);
            band.rectTransform.anchoredPosition = Vector2.zero;

            float inner = W - 80f;
            title = Label("Title", 30, Ink, TextAnchor.MiddleCenter, 0f, inner); Place(title, -50f);
            sub = Label("Sub", 19, Muted, TextAnchor.MiddleCenter, 0f, inner); Place(sub, -88f);
            for (int i = 0; i < MaxLines; i++)
            {
                names.Add(Label("Item_" + i, 22, Ink, TextAnchor.MiddleLeft, 0f, inner));
                prices.Add(Label("Price_" + i, 22, Ink, TextAnchor.MiddleRight, 0f, inner));
            }
            rule1 = UiBuild.CreateImage("Rule1", panel, Muted);
            rule1.rectTransform.anchorMin = rule1.rectTransform.anchorMax = new Vector2(0.5f, 1f);
            rule1.rectTransform.sizeDelta = new Vector2(inner, 1.5f);
            rule2 = UiBuild.CreateImage("Rule2", panel, Muted);
            rule2.rectTransform.anchorMin = rule2.rectTransform.anchorMax = new Vector2(0.5f, 1f);
            rule2.rectTransform.sizeDelta = new Vector2(inner, 1.5f);
            totalName = Label("TotalName", 23, Ink, TextAnchor.MiddleLeft, 0f, inner);
            totalValue = Label("TotalValue", 23, Ink, TextAnchor.MiddleRight, 0f, inner);
            insName = Label("InsName", 22, Green, TextAnchor.MiddleLeft, 0f, inner);
            insValue = Label("InsValue", 22, Green, TextAnchor.MiddleRight, 0f, inner);
            subName = Label("SubName", 22, Green, TextAnchor.MiddleLeft, 0f, inner);
            subValue = Label("SubValue", 22, Green, TextAnchor.MiddleRight, 0f, inner);
            payName = Label("PayName", 30, Ink, TextAnchor.MiddleLeft, 0f, inner);
            payValue = Label("PayValue", 40, Red, TextAnchor.MiddleRight, 0f, inner);
            doctor = Label("Doctor", 20, Ink, TextAnchor.MiddleLeft, 0f, inner);
            doctor.rectTransform.sizeDelta = new Vector2(inner, 60f);
            leave = Label("Leave", 20, Red, TextAnchor.MiddleLeft, 0f, inner);
            leave.rectTransform.sizeDelta = new Vector2(inner, 56f);
            care = Label("Care", 20, Green, TextAnchor.MiddleCenter, 0f, inner);
            hint = Label("Hint", 18, Muted, TextAnchor.MiddleCenter, 0f, inner);
        }

#if UNITY_EDITOR
        public void Configure(GameSession s, HudStyle h, InputActionAsset a) { session = s; style = h; inputActions = a; }
#endif
    }
}
