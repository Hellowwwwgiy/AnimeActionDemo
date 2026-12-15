using UnityEngine;
using UnityEngine.UI;

namespace AnimeDemo.Visuals
{
    /// <summary>
    /// 楼门招牌：运行时用系统字体生成世界空间文字，
    /// 这样场景里不需要序列化任何字体资源。
    /// </summary>
    public class BuildingSign : MonoBehaviour
    {
        [SerializeField] string signText = "";
        [SerializeField] float width = 4f;
        [SerializeField] float height = 0.9f;
        [SerializeField] Color color = Color.cyan;

        public void Configure(string text, float w, float h, Color tint)
        {
            signText = text;
            width = w;
            height = h;
            color = tint;
        }

        void Start()
        {
            Build();
        }

        void Build()
        {
            var canvasObject = new GameObject("SignCanvas", typeof(Canvas));
            canvasObject.transform.SetParent(transform, false);

            var canvas = canvasObject.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;

            var canvasRect = canvasObject.GetComponent<RectTransform>();
            canvasRect.sizeDelta = new Vector2(width * 100f, height * 100f);
            canvasRect.localScale = new Vector3(0.01f, 0.01f, 0.01f);

            var textObject = new GameObject("SignText", typeof(Text));
            textObject.transform.SetParent(canvasObject.transform, false);

            var text = textObject.GetComponent<Text>();
            text.font = Font.CreateDynamicFontFromOSFont(
                new[] { "Microsoft YaHei", "SimHei", "SimSun", "Arial" }, 80);
            text.text = signText;
            text.fontSize = 80;
            text.alignment = TextAnchor.MiddleCenter;
            text.color = color;
            text.resizeTextForBestFit = true;
            text.resizeTextMinSize = 20;
            text.resizeTextMaxSize = 80;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.verticalOverflow = VerticalWrapMode.Overflow;

            RectTransform textRect = text.rectTransform;
            textRect.anchorMin = Vector2.zero;
            textRect.anchorMax = Vector2.one;
            textRect.offsetMin = Vector2.zero;
            textRect.offsetMax = Vector2.zero;

            var glow = textObject.AddComponent<Outline>();
            glow.effectColor = new Color(color.r * 0.15f, color.g * 0.15f, color.b * 0.15f, 1f);
            glow.effectDistance = new Vector2(2.5f, -2.5f);
        }
    }
}
