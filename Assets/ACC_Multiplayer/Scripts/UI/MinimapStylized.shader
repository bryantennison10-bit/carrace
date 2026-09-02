// Camera replacement shader used by MinimapSystem to give the open-world minimap a clean,
// stylized "map" look: flat unlit rendering (no lighting/shadow noise), desaturated, darkened
// and tinted. Works on every object the minimap camera draws, so it needs no layer setup.
//
// Tuning is done via GLOBAL shader properties set from MinimapSystem
// (Shader.SetGlobalFloat / SetGlobalColor): _MmDarken, _MmSat, _MmContrast, _MmTint.
Shader "Hidden/MinimapStylized"
{
    Properties
    {
        _MainTex ("Base", 2D) = "white" {}
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" }
        Cull Off
        ZWrite On
        Lighting Off

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float4 _MainTex_ST;

            // Global tuning (set from MinimapSystem).
            float _MmDarken;
            float _MmSat;
            float _MmContrast;
            fixed4 _MmTint;
            // Road isolation (used on the full map): lift neutral/grey, mid-bright pixels
            // (roads/pavement) toward a visible grey so they stand out from the darkened grass.
            float _MmRoadGray;       // 0 = off (no road lift), 1 = full lift to grey.
            fixed4 _MmRoadGrayColor; // target road grey.
            float _MmRoadSelect;     // how aggressively low-chroma pixels count as "road".
            // Flat two-tone "GPS map" look (full map): replace land with a navy/purple and roads
            // with the grey above. 0 = keep textured/darkened world, 1 = fully flat map.
            fixed4 _MmLandColor;     // target land/background colour (dark navy/purple).
            float _MmMapFlatten;     // 0 = off, 1 = full flat two-tone map.

            struct appdata
            {
                float4 vertex : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            v2f vert (appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = TRANSFORM_TEX(v.uv, _MainTex);
                return o;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                fixed4 c = tex2D(_MainTex, i.uv);

                // Desaturate towards luminance.
                float l = dot(c.rgb, float3(0.299, 0.587, 0.114));
                float sat = saturate(_MmSat);
                float3 col = lerp(float3(l, l, l), c.rgb, sat);

                // Contrast around mid-grey.
                float contrast = max(0.0, _MmContrast);
                col = (col - 0.5) * contrast + 0.5;

                // Darken + tint.
                col *= saturate(1.0 - _MmDarken);
                col *= _MmTint.rgb;

                // Road isolation: roads/pavement are near-grey (low chroma) and reasonably bright,
                // while grass is green (high chroma) and dirt is brown (high chroma). roadFactor
                // is ~1 on roads/pavement and ~0 on coloured land.
                float maxc = max(c.r, max(c.g, c.b));
                float minc = min(c.r, min(c.g, c.b));
                float chroma = maxc - minc;
                float roadFactor = saturate(1.0 - chroma * max(0.0, _MmRoadSelect)) * smoothstep(0.12, 0.45, l);
                roadFactor = saturate(roadFactor * saturate(_MmRoadGray));

                // Flat two-tone map (navy land + grey roads), blended in by _MmMapFlatten. When
                // flatten is 0 we instead just lift roads to grey over the darkened world (old look).
                float3 twoTone = lerp(_MmLandColor.rgb, _MmRoadGrayColor.rgb, roadFactor);
                float flatten = saturate(_MmMapFlatten);
                float3 roadLifted = lerp(col, _MmRoadGrayColor.rgb, roadFactor);
                col = lerp(roadLifted, twoTone, flatten);

                return fixed4(saturate(col), 1.0);
            }
            ENDCG
        }
    }

    Fallback Off
}
