Shader "Plaza/Signage" {
Properties { _MainTex ("Font", 2D) = "white" {} }
SubShader {
 Tags { "Queue"="Transparent" "RenderType"="Transparent" }
 Pass {
  Cull Back ZWrite Off ZTest LEqual Blend SrcAlpha OneMinusSrcAlpha
  HLSLPROGRAM
  #pragma vertex vert
  #pragma fragment frag
  #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
  struct V { float4 position:SV_POSITION; float2 uv:TEXCOORD0; half4 color:COLOR; };
  TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
  V vert(float3 position:POSITION, float2 uv:TEXCOORD0, half4 color:COLOR) {
   V o; o.position=TransformObjectToHClip(position); o.uv=uv; o.color=color; return o;
  }
  half4 frag(V i):SV_Target { return half4(i.color.rgb,i.color.a*SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,i.uv).a); }
  ENDHLSL
 }
}
}
