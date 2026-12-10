using UnityEditor;
using UnityEditor.Overlays;
using UnityEditor.UIElements;
using UnityEngine.UIElements;

namespace NurIeren.Adjusteur
{
    /// <summary>SceneView上に出るadjust'eurの操作パネル(ボタン)。</summary>
    [Overlay(typeof(SceneView), "adjust'eur", true)]
    public class AdjusteurOverlay : Overlay
    {
        public override VisualElement CreatePanelContent()
        {
            var root = new VisualElement();
            root.style.minWidth = 240;

            var button = new Button(() => AdjusteurController.Enabled = !AdjusteurController.Enabled);
            button.style.height = 28;

            var method = new EnumField("色空間", AdjusteurController.Method);
            method.RegisterValueChangedCallback(e => AdjusteurController.Method = (ColorMethod)e.newValue);

            var mode = new EnumField("表示", AdjusteurController.Mode);
            mode.RegisterValueChangedCallback(e => AdjusteurController.Mode = (HsvMode)e.newValue);

            Slider MakeSlider(string label, float min, float max, float value, System.Action<float> set)
            {
                var s = new Slider(label, min, max) { showInputField = true, value = value };
                s.RegisterValueChangedCallback(e => set(e.newValue));
                return s;
            }

            var curve = MakeSlider("彩度カーブ", 1f, 10f, AdjusteurController.Curve, v => AdjusteurController.Curve = v);
            var floor = MakeSlider("ノイズ除去", 0f, 0.15f, AdjusteurController.Floor, v => AdjusteurController.Floor = v);
            var blur = MakeSlider("色ぼかし(px)", 0f, 6f, AdjusteurController.Blur, v => AdjusteurController.Blur = v);
            var flat = MakeSlider("明度フラット", 0f, 1f, AdjusteurController.ValueFlatten, v => AdjusteurController.ValueFlatten = v);
            var fv = MakeSlider("基準明度", 0f, 1f, AdjusteurController.FlatValue, v => AdjusteurController.FlatValue = v);

            void Show(VisualElement e, bool on) => e.style.display = on ? DisplayStyle.Flex : DisplayStyle.None;

            void Refresh()
            {
                button.text = AdjusteurController.Enabled ? "色相・彩度・明度表示: ON" : "色相・彩度・明度表示: OFF";
                method.SetValueWithoutNotify(AdjusteurController.Method);
                mode.SetValueWithoutNotify(AdjusteurController.Mode);
                curve.SetValueWithoutNotify(AdjusteurController.Curve);
                floor.SetValueWithoutNotify(AdjusteurController.Floor);
                blur.SetValueWithoutNotify(AdjusteurController.Blur);
                flat.SetValueWithoutNotify(AdjusteurController.ValueFlatten);
                fv.SetValueWithoutNotify(AdjusteurController.FlatValue);

                var m = AdjusteurController.Mode;
                Show(curve, m == HsvMode.Combined || m == HsvMode.SaturationOnly);
                Show(floor, m != HsvMode.ValueOnly);
                // シェーダーは _Mode < 2.5（Combined / HueOnly / SaturationOnly）でぼかしを適用するため、ValueOnly 以外で表示する
                Show(blur, m != HsvMode.ValueOnly);
                Show(flat, m == HsvMode.Combined);
                Show(fv, m == HsvMode.Combined || m == HsvMode.HueOnly);
            }

            root.Add(button);
            root.Add(method);
            root.Add(mode);
            root.Add(curve);
            root.Add(floor);
            root.Add(blur);
            root.Add(flat);
            root.Add(fv);

            AdjusteurController.Changed += Refresh;
            root.RegisterCallback<DetachFromPanelEvent>(_ => AdjusteurController.Changed -= Refresh);
            Refresh();
            return root;
        }
    }
}
