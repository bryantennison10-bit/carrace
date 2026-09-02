Shader "UI/MirrorMask"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _MaskTex ("Mask Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        
        _StencilComp ("Stencil Comparison", Float) = 8
        _Stencil ("Stencil ID", Float) = 0
        _StencilOp ("Stencil Operation", Float) = 0
        _StencilWriteMask ("Stencil Write Mask", Float) = 255
        _StencilReadMask ("Stencil Read Mask", Float) = 255
        
        _ColorMask ("Color Mask", Float) = 15
    }
    
    SubShader
    {
        Tags
        {
            "Queue"="Transparent"
            "IgnoreProjector"="True"
            "RenderType"="Transparent"
            "PreviewType"="Plane"
            "CanUseSpriteAtlas"="True"
        }
        
        Stencil
        {
            Ref [_Stencil]
            Comp [_StencilComp]
            Pass [_StencilOp]
            ReadMask [_StencilReadMask]
            WriteMask [_StencilWriteMask]
        }
        
        Cull Off
        Lighting Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha
        ColorMask [_ColorMask]
        
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            
            struct appdata_t
            {
                float4 vertex : POSITION;
                float2 texcoord : TEXCOORD0;
                float4 color : COLOR;
            };
            
            struct v2f
            {
                float4 vertex : SV_POSITION;
                half2 texcoord : TEXCOORD0;
                fixed4 color : COLOR;
            };
            
            sampler2D _MainTex;
            sampler2D _MaskTex;
            fixed4 _Color;
            float4 _MainTex_ST;
            
            v2f vert(appdata_t IN)
            {
                v2f OUT;
                OUT.vertex = UnityObjectToClipPos(IN.vertex);
                OUT.texcoord = TRANSFORM_TEX(IN.texcoord, _MainTex);
                OUT.color = IN.color * _Color;
                return OUT;
            }
            
            fixed4 frag(v2f IN) : SV_Target
            {
                // Sample the main texture (rear view camera)
                fixed4 color = tex2D(_MainTex, IN.texcoord);
                
                // Sample the mask texture (mirror sprite shape)
                // Use the same UV coordinates to ensure proper alignment
                fixed4 mask = tex2D(_MaskTex, IN.texcoord);
                
                // On mobile, ensure we're reading the alpha channel correctly
                // Some mobile devices handle texture formats differently
                fixed maskAlpha = mask.a;
                
                // If mask alpha is very low, it might be reading RGB instead
                // Fallback: use average of RGB as mask if alpha is near zero
                if (maskAlpha < 0.01)
                {
                    maskAlpha = (mask.r + mask.g + mask.b) / 3.0;
                }
                
                // Apply mask to color
                color.a = maskAlpha;
                color.rgb *= IN.color.rgb * _Color.rgb;
                
                // Ensure we return visible color when mask is present
                return color;
            }
            ENDCG
        }
    }
}
