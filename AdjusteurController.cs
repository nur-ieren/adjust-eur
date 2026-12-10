using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace NurIeren.Adjusteur
{
    public enum HsvMode { Combined, HueOnly, SaturationOnly, ValueOnly }
    public enum ColorMethod { HSV, OKLCH }

    /// <summary>
    /// SceneViewに画面全体のHSV/OKLCH分析表示を重ねる。
    /// 対応パイプラインは Built-in Render Pipeline と URP のみ（HDRP非対応）。
    /// BIRP では SceneViewカメラに CommandBuffer を差し込み、
    /// URP では AdjusteurRendererFeature（URP/ フォルダ）が描画する。
    /// </summary>
    [InitializeOnLoad]
    public static class AdjusteurController
    {
        const string ShaderName = "Hidden/nur_ieren/Adjusteur";
        const string CbName = "adjust'eur";
        const string Key = "nur_ieren.adjusteur.";
        const string MenuPath = "nur_ieren/adjust'eur";
        const CameraEvent Evt = CameraEvent.AfterImageEffects;

        public static event Action Changed;

        static Material _mat;
        static CommandBuffer _cb;
        static readonly HashSet<Camera> _attached = new HashSet<Camera>();
        static bool _unsupportedWarned;
        static bool _featureWarned;

        enum PipelineKind { BuiltIn, Urp, Unsupported }

        static PipelineKind CurrentPipeline
        {
            get
            {
                var rp = GraphicsSettings.currentRenderPipeline;
                if (rp == null) return PipelineKind.BuiltIn;
                // URP アセンブリへ直接参照せず型名で判定する
                // （BIRPプロジェクトにURPパッケージが無くてもコンパイルできるようにするため）
                return rp.GetType().FullName == "UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset"
                    ? PipelineKind.Urp
                    : PipelineKind.Unsupported;
            }
        }

        public static bool Enabled
        {
            get => EditorPrefs.GetBool(Key + "Enabled", false);
            set { EditorPrefs.SetBool(Key + "Enabled", value); Apply(); }
        }
        public static HsvMode Mode
        {
            get => (HsvMode)EditorPrefs.GetInt(Key + "Mode", 0);
            set { EditorPrefs.SetInt(Key + "Mode", (int)value); Apply(); }
        }
        public static ColorMethod Method
        {
            get => (ColorMethod)EditorPrefs.GetInt(Key + "Method", 1);
            set { EditorPrefs.SetInt(Key + "Method", (int)value); Apply(); }
        }
        public static float Curve
        {
            get => EditorPrefs.GetFloat(Key + "Curve", 3f);
            set { EditorPrefs.SetFloat(Key + "Curve", value); Apply(); }
        }
        public static float Floor
        {
            get => EditorPrefs.GetFloat(Key + "Floor", 0.03f);
            set { EditorPrefs.SetFloat(Key + "Floor", value); Apply(); }
        }
        public static float Blur
        {
            get => EditorPrefs.GetFloat(Key + "Blur", 2f);
            set { EditorPrefs.SetFloat(Key + "Blur", value); Apply(); }
        }
        public static float ValueFlatten
        {
            get => EditorPrefs.GetFloat(Key + "ValueFlatten", 0.8f);
            set { EditorPrefs.SetFloat(Key + "ValueFlatten", value); Apply(); }
        }
        public static float FlatValue
        {
            get => EditorPrefs.GetFloat(Key + "FlatValue", 0.8f);
            set { EditorPrefs.SetFloat(Key + "FlatValue", value); Apply(); }
        }

        static AdjusteurController()
        {
            AssemblyReloadEvents.beforeAssemblyReload += Detach;
            EditorApplication.quitting += Detach;
            SceneView.duringSceneGui += OnSceneGui;
            EditorApplication.delayCall += Apply;
        }

        [MenuItem(MenuPath, false, 1000)]
        static void Toggle() => Enabled = !Enabled;

        [MenuItem(MenuPath, true)]
        static bool ToggleValidate()
        {
            Menu.SetChecked(MenuPath, Enabled);
            return true;
        }

        static void OnSceneGui(SceneView sv)
        {
            if (!Enabled || sv == null || sv.camera == null) return;
            // CommandBuffer 差し込みは BIRP 専用。URP では RendererFeature が描画する
            if (CurrentPipeline != PipelineKind.BuiltIn) return;
            if (!_attached.Contains(sv.camera) && EnsureResources()) Attach(sv.camera);
        }

        static void Apply()
        {
            if (Enabled && CurrentPipeline == PipelineKind.Unsupported)
            {
                // 対応は BIRP と URP のみ。HDRP 等では何も起きないまま有効表示にせず、警告して無効化する
                if (!_unsupportedWarned)
                {
                    _unsupportedWarned = true;
                    Debug.LogWarning("[nur_ieren] adjust'eur は Built-in Render Pipeline と URP のみ対応です。このプロジェクトのパイプラインでは動作しないため無効化しました。");
                }
                EditorPrefs.SetBool(Key + "Enabled", false);
                Detach();
                SceneView.RepaintAll();
                Changed?.Invoke();
                return;
            }

            if (Enabled && CurrentPipeline == PipelineKind.Urp)
            {
                // 描画は AdjusteurRendererFeature が EditorPrefs を読んで行う
                Detach();
                WarnIfFeatureMissing();
            }
            else if (Enabled && EnsureResources())
            {
                UpdateMaterial();
                foreach (SceneView sv in SceneView.sceneViews)
                    if (sv != null && sv.camera != null && !_attached.Contains(sv.camera))
                        Attach(sv.camera);
            }
            else
            {
                Detach();
            }
            SceneView.RepaintAll();
            Changed?.Invoke();
        }

        static void WarnIfFeatureMissing()
        {
            var rp = GraphicsSettings.currentRenderPipeline;
            if (rp == null) return;
            var so = new SerializedObject(rp);
            var list = so.FindProperty("m_RendererDataList");
            if (list == null || !list.isArray) return;
            for (int i = 0; i < list.arraySize; i++)
            {
                var data = list.GetArrayElementAtIndex(i).objectReferenceValue;
                if (data == null) continue;
                var feats = new SerializedObject(data).FindProperty("m_RendererFeatures");
                if (feats == null || !feats.isArray) continue;
                for (int j = 0; j < feats.arraySize; j++)
                {
                    var f = feats.GetArrayElementAtIndex(j).objectReferenceValue;
                    if (f != null && f.GetType().Name == "AdjusteurRendererFeature")
                    {
                        _featureWarned = false;
                        return;
                    }
                }
            }
            if (_featureWarned) return;
            _featureWarned = true;
            Debug.LogWarning("[nur_ieren] adjust'eur: URP Renderer アセットに AdjusteurRendererFeature が追加されていません。Renderer アセットの Renderer Features に追加してください。");
        }

        static bool EnsureResources()
        {
            if (_mat == null)
            {
                Shader shader = null;
                foreach (var guid in AssetDatabase.FindAssets("Adjusteur t:Shader"))
                {
                    var s = AssetDatabase.LoadAssetAtPath<Shader>(AssetDatabase.GUIDToAssetPath(guid));
                    if (s != null && s.name == ShaderName) { shader = s; break; }
                }
                if (shader == null)
                {
                    Debug.LogError("[nur_ieren] Adjusteur.shader が見つかりません。ファイル名を変更せず（Adjusteur.shader のまま）、プロジェクト内に配置してください。検索はファイル名とシェーダー内部名 Hidden/nur_ieren/Adjusteur の一致で行われます。");
                    EditorPrefs.SetBool(Key + "Enabled", false);
                    return false;
                }
                _mat = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
            }
            if (_cb == null)
            {
                _cb = new CommandBuffer { name = CbName };
                int tmp = Shader.PropertyToID("_NurIerenHsvTmp");
                _cb.GetTemporaryRT(tmp, -1, -1, 0, FilterMode.Bilinear);
                _cb.Blit(BuiltinRenderTextureType.CameraTarget, tmp);
                _cb.Blit(tmp, BuiltinRenderTextureType.CameraTarget, _mat);
                _cb.ReleaseTemporaryRT(tmp);
            }
            return true;
        }

        static void UpdateMaterial()
        {
            if (_mat == null) return;
            _mat.SetFloat("_Mode", (float)Mode);
            _mat.SetFloat("_Method", (float)Method);
            _mat.SetFloat("_Curve", Curve);
            _mat.SetFloat("_Floor", Floor);
            _mat.SetFloat("_Blur", Blur);
            _mat.SetFloat("_ValueFlatten", ValueFlatten);
            _mat.SetFloat("_FlatValue", FlatValue);
        }

        static void Attach(Camera cam)
        {
            RemoveByName(cam);
            cam.AddCommandBuffer(Evt, _cb);
            _attached.Add(cam);
        }

        static void RemoveByName(Camera cam)
        {
            if (cam == null) return;
            foreach (var cb in cam.GetCommandBuffers(Evt))
                if (cb.name == CbName) cam.RemoveCommandBuffer(Evt, cb);
        }

        static void Detach()
        {
            foreach (var cam in _attached) RemoveByName(cam);
            _attached.Clear();
            foreach (SceneView sv in SceneView.sceneViews)
                if (sv != null) RemoveByName(sv.camera);
            _cb?.Release();
            _cb = null;
        }
    }
}
