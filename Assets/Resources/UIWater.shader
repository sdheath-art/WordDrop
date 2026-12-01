Shader "UI/Water"
{
    // HOME SCREEN MOVING WATER (2026-11-30, Spencer's recording of a reference home screen: the sea's colour never changes, pale
    // crests fade in and out more or less in place, the whole pattern is new every 1-2 seconds, nothing visibly scrolls).
    // UI-Default plumbing + : where _MaskTex is white (the sea), thin crests from a tileable texture (R) are shown through slow
    // moving "gates" (the same texture's G channel sliding the other way), so a crest appears, drifts a little and fades. A third
    // slow layer gives the broad light/dark swell and a faint wobble of the painted water underneath. Two cheap texture reads more
    // than a plain image per layer - fine on phones.
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _MaskTex ("Sea mask (white = water)", 2D) = "black" {}
        _CrestTex ("Crests (R) + swell (G), tileable", 2D) = "black" {}
        _Mask2Tex ("Cloth mask (R: 0 pinned .. 1 free end)", 2D) = "black" {}
        _Cloth ("Cloth sway (fraction of the width)", Float) = 0.0032
        _ClothSpeed ("Cloth speed", Float) = 2.4
        _Foam ("Shore foam", Float) = 0.55
        _FoamSpeed ("Shore foam speed", Float) = 0.9
        _ShoreDark ("Darker water at the foot of the walls", Float) = 0.30
        _CrestColor ("Crest colour", Color) = (0.66, 0.88, 0.97, 1)
        _Strength ("Crest strength", Float) = 0.75
        _Scale ("Tiles across the width", Float) = 3.0
        _Speed ("Speed", Float) = 0.07
        _Aspect ("Height / width of the picture", Float) = 2.17
        _Swell ("Swell light/dark", Float) = 0.10
        _Wobble ("Wobble of the painted water", Float) = 0.004
        _Gate ("Crest gate (higher = fewer crests)", Float) = 0.60
        _Fall ("Waterfall streaks", Float) = 0.55
        _Fount ("Fountain shimmer", Float) = 0.6
        _StencilComp ("Stencil Comparison", Float) = 8
        _Stencil ("Stencil ID", Float) = 0
        _StencilOp ("Stencil Operation", Float) = 0
        _StencilWriteMask ("Stencil Write Mask", Float) = 255
        _StencilReadMask ("Stencil Read Mask", Float) = 255
        _ColorMask ("Color Mask", Float) = 15
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "IgnoreProjector"="True" "RenderType"="Transparent" "PreviewType"="Plane" "CanUseSpriteAtlas"="True" }
        Stencil { Ref [_Stencil] Comp [_StencilComp] Pass [_StencilOp] ReadMask [_StencilReadMask] WriteMask [_StencilWriteMask] }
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
            struct appdata_t { float4 vertex : POSITION; float4 color : COLOR; float2 texcoord : TEXCOORD0; };
            struct v2f { float4 vertex : SV_POSITION; fixed4 color : COLOR; float2 texcoord : TEXCOORD0; };
            sampler2D _MainTex; sampler2D _MaskTex; sampler2D _CrestTex; sampler2D _Mask2Tex;
            fixed4 _Color; fixed4 _CrestColor;
            float _Strength, _Scale, _Speed, _Aspect, _Swell, _Wobble, _Gate, _Fall, _Fount, _Cloth, _ClothSpeed, _Foam, _FoamSpeed, _ShoreDark;
            v2f vert (appdata_t v)
            {
                v2f o; o.vertex = UnityObjectToClipPos(v.vertex); o.texcoord = v.texcoord; o.color = v.color * _Color; return o;
            }
            // the mask and crest textures are plain data; in a Linear project an sRGB import darkens them, so undo that
            float D(float x) { return pow(saturate(x), 0.4545); }
            fixed4 frag (v2f i) : SV_Target
            {
                float2 uv = i.texcoord;
                fixed4 mk = tex2D(_MaskTex, uv);
                float m = D(mk.r), mf = D(mk.g), mb = D(mk.b);   // sea, waterfalls, fountain
                float2 p = float2(uv.x, uv.y * _Aspect) * _Scale;
                float t = _Time.y * _Speed;
                float sw  = D(tex2D(_CrestTex, p * 0.35 + float2( t * 0.25,  t * 0.15)).g);
                float sw2 = D(tex2D(_CrestTex, p * 0.50 + float2(-t * 0.20,  t * 0.22) + 0.5).g);
                float a   = D(tex2D(_CrestTex, p        + float2( t * 0.35,  t * 0.10)).r);
                float b   = D(tex2D(_CrestTex, p * 1.37 + float2(-t * 0.30,  t * 0.16) + 0.37).r);
                float g1  = D(tex2D(_CrestTex, p * 0.60 + float2(-t * 1.30,  t * 0.90)).g);
                float g2  = D(tex2D(_CrestTex, p * 0.45 + float2( t * 1.10, -t * 0.70) + 0.3).g);
                float crest = saturate(a * smoothstep(_Gate, _Gate + 0.2, g1) + b * smoothstep(_Gate, _Gate + 0.2, g2) * 0.85);
                // CLOTH: banners sway sideways in a slow wave that is pinned at the rod and grows toward the free end
                fixed4 mk2 = tex2D(_Mask2Tex, uv);
                float cl = D(mk2.r);
                float wave = sin(_Time.y * _ClothSpeed + uv.y * _Aspect * 38.0 + uv.x * 31.0) + 0.45 * sin(_Time.y * _ClothSpeed * 1.7 + uv.y * _Aspect * 61.0 + uv.x * 17.0);
                float2 cuv = float2(wave * _Cloth * cl, 0);
                fixed4 col = tex2D(_MainTex, uv + cuv + (float2(sw, sw2) - 0.5) * _Wobble * m);
                col.rgb *= 1.0 + (sw - 0.5) * 2.0 * _Swell * m;
                col.rgb = lerp(col.rgb, _CrestColor.rgb, crest * _Strength * m);
                // DEEP WATER AT THE WALL: the sea is darker right under the foam line and eases back to normal further out
                float dw = D(mk2.b);
                // (the project renders in LINEAR light: a 30% darker picture needs x0.7^2.2 here - the first version multiplied by
                //  0.7 directly, which shows as only ~6% darker; Spencer: "i dont really notice anything")
                float3 dk = 1.0 - _ShoreDark * dw * dw * (0.88 + 0.12 * sin(_Time.y * _FoamSpeed * 0.7 + sw * 6.0)) * float3(1.0, 0.97, 0.72);
                col.rgb *= pow(saturate(dk), 2.2);
                // SHORE FOAM (11-30 v3, from Spencer's reference: a THIN line, about 0.27% of the picture's width, brightest right at
                // the stone and feathering away into the water, uneven in thickness (1-7 px there), missing in places, pale
                // blue-white rather than white). sh = 1 at the stone .. 0 about 11 px out.
                float sh = D(mk2.g);
                float2 fq = float2(uv.x, uv.y * _Aspect);
                // 11-30 v4 (Spencer: "the foam should have some movement should it not?"): v3 only drifted very slowly and read as still.
                // Now the line LAPS - it swells out from the stone and draws back, a little out of step along the wall - and each
                // lap throws a thin wash that slides outward and fades.
                float n1 = D(tex2D(_CrestTex, fq * 7.0 + float2(_Time.y * 0.050, _Time.y * 0.030)).g);          // how thick, here
                float n2 = D(tex2D(_CrestTex, fq * 11.0 + float2(-_Time.y * 0.060, _Time.y * 0.036) + 0.37).g); // is there foam, here
                float lapPh = _Time.y * _FoamSpeed * 1.9 + n1 * 9.0 + sw * 5.0;
                float lap = 0.5 + 0.5 * sin(lapPh);
                float thick = 0.10 + 0.34 * n1 * n1 + 0.34 * lap * lap;
                float body = smoothstep(1.0 - thick, 1.0 - thick * 0.25, sh);                                   // soft lower edge, full at the stone
                float there = 0.30 + 0.70 * smoothstep(0.30, 0.52, n2);
                float wp = frac(lapPh / 6.2832 + 0.25);                                                         // one wash per lap, leaving as the line draws back
                float wq = (sh - (0.72 - 0.62 * wp)) / 0.10;
                float wash = exp(-wq * wq) * (1.0 - wp) * (1.0 - wp) * 0.55;
                float foam = saturate(body * there + wash * there) * step(0.02, sh);
                col.rgb = lerp(col.rgb, fixed3(0.80, 0.94, 1.0), foam * _Foam);
                // WATERFALLS: long thin streaks of light running DOWN (the screen's own clock, not the sea's slow one)
                float ft = _Time.y;
                float s1 = D(tex2D(_CrestTex, float2(uv.x * 46.0, uv.y * _Aspect * 3.6 + ft * 0.90)).g);   // 11-30: shorter streaks (were stretched too tall)
                float s2 = D(tex2D(_CrestTex, float2(uv.x * 71.0 + 0.4, uv.y * _Aspect * 5.0 + ft * 1.30)).g);
                float streak = smoothstep(0.45, 0.8, s1 * 0.6 + s2 * 0.6);
                col.rgb = lerp(col.rgb, fixed3(1, 1, 1), streak * _Fall * mf);
                col.rgb *= 1.0 - (1.0 - streak) * 0.10 * mf;
                // FOUNTAIN: quick small glints
                float f1 = D(tex2D(_CrestTex, uv * float2(1, _Aspect) * 14.0 + float2(ft * 0.30, ft * 0.42)).g);
                float f2 = D(tex2D(_CrestTex, uv * float2(1, _Aspect) * 19.0 + float2(-ft * 0.36, ft * 0.25) + 0.6).g);
                col.rgb = lerp(col.rgb, fixed3(1, 1, 1), smoothstep(0.30, 0.50, f1 * f2) * _Fount * mb);
                return col * i.color;
            }
            ENDCG
        }
    }
}
