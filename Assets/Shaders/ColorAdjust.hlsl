// Photoshop-style Hue/Saturation/Lightness + Levels, shared by the sprite and UI colour-adjust shaders.
// Works on gamma-encoded (sRGB) values in 0..1, like Photoshop. No dependencies, so it can be
// included from both HLSLPROGRAM (URP) and CGPROGRAM (UI) shaders.
#ifndef TRIPLEPICK_COLOR_ADJUST_INCLUDED
#define TRIPLEPICK_COLOR_ADJUST_INCLUDED

float3 CA_RgbToHsl(float3 c)
{
    float mx = max(c.r, max(c.g, c.b));
    float mn = min(c.r, min(c.g, c.b));
    float l = (mx + mn) * 0.5;
    float d = mx - mn;
    float h = 0, s = 0;
    if (d > 1e-5)
    {
        s = l > 0.5 ? d / (2.0 - mx - mn) : d / (mx + mn);
        if (mx == c.r)      h = (c.g - c.b) / d + (c.g < c.b ? 6.0 : 0.0);
        else if (mx == c.g) h = (c.b - c.r) / d + 2.0;
        else                h = (c.r - c.g) / d + 4.0;
        h /= 6.0;
    }
    return float3(h, s, l);
}

float3 CA_HslToRgb(float3 hsl)
{
    float3 rgb = saturate(abs(frac(hsl.x + float3(0.0, 2.0 / 3.0, 1.0 / 3.0)) * 6.0 - 3.0) - 1.0);
    float chroma = (1.0 - abs(2.0 * hsl.z - 1.0)) * hsl.y;
    return (rgb - 0.5) * chroma + hsl.z;
}

// hue: degrees (-180..180); sat, light: -1..1
// inB, inW: input shadows / highlights (0..1); gamma: midtones (0.01..9.99); outB, outW: output range (0..1)
float3 CA_Adjust(float3 c, float hue, float sat, float light, float inB, float inW, float gamma, float outB, float outW)
{
    // ---- Hue / Saturation / Lightness (Photoshop "Master" channel)
    if (abs(hue) > 1e-4)
    {
        float3 hsl = CA_RgbToHsl(c);
        hsl.x = frac(hsl.x + hue / 360.0 + 1.0);
        c = CA_HslToRgb(hsl);
    }
    if (abs(sat) > 1e-4)
    {
        float mx = max(c.r, max(c.g, c.b));
        float mn = min(c.r, min(c.g, c.b));
        float gray = (mx + mn) * 0.5;                    // HSL lightness: greys stay put
        float k = sat < 0 ? 1.0 + sat                    // -100 = fully desaturated
                          : 1.0 / max(1e-3, 1.0 - sat);  // +100 pushes colours to full saturation
        c = saturate(gray + (c - gray) * k);
    }
    if (light < 0) c *= 1.0 + light;                     // -100 = black
    else           c += (1.0 - c) * light;               // +100 = white

    // ---- Levels: input shadows / midtones (gamma) / highlights, then output range
    inW = max(inW, inB + 1.0 / 255.0);
    gamma = max(gamma, 0.01);
    c = saturate((c - inB) / (inW - inB));
    c = pow(c, 1.0 / gamma);
    return lerp(float3(outB, outB, outB), float3(outW, outW, outW), c);
}

// sRGB <-> linear (exact piecewise curves), for projects in Linear colour space.
float3 CA_LinearToSRGB(float3 c)
{
    c = max(c, 0.0);
    float3 lo = c * 12.92;
    float3 hi = 1.055 * pow(c, 1.0 / 2.4) - 0.055;
    return float3(c.r <= 0.0031308 ? lo.r : hi.r, c.g <= 0.0031308 ? lo.g : hi.g, c.b <= 0.0031308 ? lo.b : hi.b);
}

float3 CA_SRGBToLinear(float3 c)
{
    float3 lo = c / 12.92;
    float3 hi = pow((c + 0.055) / 1.055, 2.4);
    return float3(c.r <= 0.04045 ? lo.r : hi.r, c.g <= 0.04045 ? lo.g : hi.g, c.b <= 0.04045 ? lo.b : hi.b);
}

#endif
