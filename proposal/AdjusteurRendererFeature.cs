#if NURIEREN_ADJUSTEUR_URP
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.RenderGraphModule.Util;
using UnityEngine.Rendering.Universal;
#if UNITY_EDITOR
using UnityEditor;
#endif

namespace NurIeren.Adjusteur
{
    /// <summary>
    /// adjust'eur の URP 用描画。SceneView カメラにだけ全画面パスを適用する。
    /// 設定は AdjusteurController が EditorPrefs に保存した値を読む
    /// （Editor アセンブリへの参照を持たないため）。
    /// Player ビルドでは何もしない（SceneView カメラが存在しないため）。
    /// </summary>
    public sealed class AdjusteurRendererFeature : ScriptableRendererFeature
    {
        const string PrefKey = "nur_ieren.adjusteur.";

        Material _material;
        AdjusteurPass _pass;

        public override void Create()
        {
#if UNITY_EDITOR
            var shader = Shader.Find("Hidden/nur_ieren/Adjusteur");
            if (shader != null)
                _material = CoreUtils.CreateEngineMaterial(shader);
#endif
            _pass = new AdjusteurPass
            {
                renderPassEvent = RenderPassEvent.AfterRenderingPostProcessing
            };
        }

        public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
        {
#if UNITY_EDITOR
            if (_material == null || _pass == null) return;
            if (renderingData.cameraData.cameraType != CameraType.SceneView) return;
            if (!EditorPrefs.GetBool(PrefKey + "Enabled", false)) return;

            _material.SetFloat("_Mode", EditorPrefs.GetInt(PrefKey + "Mode", 0));
            _material.SetFloat("_Method", EditorPrefs.GetInt(PrefKey + "Method", 1));
            _material.SetFloat("_Curve", EditorPrefs.GetFloat(PrefKey + "Curve", 3f));
            _material.SetFloat("_Floor", EditorPrefs.GetFloat(PrefKey + "Floor", 0.03f));
            _material.SetFloat("_Blur", EditorPrefs.GetFloat(PrefKey + "Blur", 2f));
            _material.SetFloat("_ValueFlatten", EditorPrefs.GetFloat(PrefKey + "ValueFlatten", 0.8f));
            _material.SetFloat("_FlatValue", EditorPrefs.GetFloat(PrefKey + "FlatValue", 0.8f));

            _pass.Setup(_material);
            renderer.EnqueuePass(_pass);
#endif
        }

        protected override void Dispose(bool disposing)
        {
            _pass?.ReleaseTemp();
            CoreUtils.Destroy(_material);
            _material = null;
        }

        sealed class AdjusteurPass : ScriptableRenderPass
        {
            Material _material;
            RTHandle _temp;

            public void Setup(Material material) => _material = material;

            public void ReleaseTemp()
            {
                _temp?.Release();
                _temp = null;
            }

            sealed class PassData
            {
                public TextureHandle Source;
                public Material Material;
                public Vector4 TexelSize;
            }

            public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData)
            {
                var resourceData = frameData.Get<UniversalResourceData>();
                var cameraData = frameData.Get<UniversalCameraData>();
                if (cameraData.cameraType != CameraType.SceneView) return;

                var source = resourceData.activeColorTexture;
                if (!source.IsValid() || resourceData.isActiveTargetBackBuffer) return;

                var desc = renderGraph.GetTextureDesc(source);
                desc.name = "_AdjusteurTemp";
                desc.clearBuffer = false;
                var destination = renderGraph.CreateTexture(desc);

                var targetDesc = cameraData.cameraTargetDescriptor;
                var texelSize = new Vector4(
                    1f / Mathf.Max(1, targetDesc.width),
                    1f / Mathf.Max(1, targetDesc.height),
                    targetDesc.width,
                    targetDesc.height);

                using (var builder = renderGraph.AddRasterRenderPass<PassData>("adjust'eur", out var passData))
                {
                    passData.Source = source;
                    passData.Material = _material;
                    passData.TexelSize = texelSize;
                    builder.UseTexture(source);
                    builder.SetRenderAttachment(destination, 0);
                    builder.SetRenderFunc(static (PassData data, RasterGraphContext ctx) =>
                    {
                        data.Material.SetVector("_AdjusteurTexelSize", data.TexelSize);
                        Blitter.BlitTexture(ctx.cmd, data.Source, new Vector4(1f, 1f, 0f, 0f), data.Material, 0);
                    });
                }

                renderGraph.AddCopyPass(destination, source, passName: "adjust'eur copy back");
            }

            // RenderGraph 互換モード（Compatibility Mode）用。
            // 同じテクスチャを読みながら書く自己ブリットは未定義動作のため、
            // RenderGraph 経路と同じく一時テクスチャへ描いてから戻す
            public override void Execute(ScriptableRenderContext context, ref RenderingData renderingData)
            {
                if (_material == null) return;
                if (renderingData.cameraData.cameraType != CameraType.SceneView) return;

                var color = renderingData.cameraData.renderer.cameraColorTargetHandle;
                if (color == null) return;

                var desc = renderingData.cameraData.cameraTargetDescriptor;
                desc.depthBufferBits = 0;
                desc.msaaSamples = 1;
                RenderingUtils.ReAllocateHandleIfNeeded(
                    ref _temp, desc, FilterMode.Bilinear, TextureWrapMode.Clamp,
                    name: "_AdjusteurTemp");

                _material.SetVector("_AdjusteurTexelSize", new Vector4(
                    1f / Mathf.Max(1, desc.width),
                    1f / Mathf.Max(1, desc.height),
                    desc.width,
                    desc.height));

                var cmd = CommandBufferPool.Get("adjust'eur");
                Blitter.BlitCameraTexture(cmd, color, _temp, _material, 0);
                Blitter.BlitCameraTexture(cmd, _temp, color);
                context.ExecuteCommandBuffer(cmd);
                CommandBufferPool.Release(cmd);
            }
        }
    }
}
#endif
