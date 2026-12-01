using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.RenderGraphModule.Util;
using UnityEngine.Rendering.Universal;

public sealed class PsxColorFeature : ScriptableRendererFeature
{
    [SerializeField] private Material colorMaterial;

    private ColorPass pass;

    public override void Create()
    {
        pass = new ColorPass(colorMaterial)
        {
            renderPassEvent = RenderPassEvent.BeforeRenderingPostProcessing,
            requiresIntermediateTexture = true
        };
    }

    public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
    {
        if (colorMaterial != null && renderingData.cameraData.cameraType == CameraType.Game)
            renderer.EnqueuePass(pass);
    }

    private sealed class ColorPass : ScriptableRenderPass
    {
        private static readonly int SceneSource = Shader.PropertyToID("_SceneSource");
        private readonly Material material;

        public ColorPass(Material material)
        {
            this.material = material;
        }

        public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData)
        {
            var resources = frameData.Get<UniversalResourceData>();
            if (resources.isActiveTargetBackBuffer) return;

            TextureHandle source = resources.activeColorTexture;
            var descriptor = renderGraph.GetTextureDesc(source);
            descriptor.name = "PSX camera color";
            descriptor.clearBuffer = false;
            TextureHandle destination = renderGraph.CreateTexture(descriptor);

            var blit = new RenderGraphUtils.BlitMaterialParameters(source, destination, material, 0)
            {
                sourceTexturePropertyID = SceneSource
            };
            renderGraph.AddBlitPass(blit, passName: "PSX color and pixel grid");
            resources.cameraColor = destination;
        }
    }
}
