// ToonLit.hlsl
// Shared HLSL include for common math used by ToonLit.shader passes.
// Include this file rather than duplicating utility functions.

#ifndef TOON_LIT_HLSL
#define TOON_LIT_HLSL

// ─── Quantize a float value into <numBands> discrete steps ──────────────────
// Example: QuantizeToon(0.72, 3) → 0.667 (2 of 3 bands)
float QuantizeToon(float value, int numBands)
{
    return floor(value * numBands) / numBands;
}

// ─── Hard-edge step function for specular highlights ────────────────────────
// Returns 1.0 if value >= threshold, else 0.0
float HardStep(float value, float threshold)
{
    return step(threshold, value);
}

// ─── Classic vertex extrusion offset ─────────────────────────────────────────
// posWS    : object vertex world-space position
// normalWS : vertex world-space normal (must be normalized)
// width    : extrusion distance in world units
float3 ExtrudeOutline(float3 posWS, float3 normalWS, float width)
{
    return posWS + normalWS * width;
}

// ─── Ambient occlusion approximation (no texture) ────────────────────────────
// Returns a fake AO factor based on world-space Y: lower = darker
float SimpleAO(float worldY, float groundY, float aoStrength)
{
    float dist = max(0.0, worldY - groundY);
    return 1.0 - saturate(aoStrength / (dist + 1.0));
}

#endif // TOON_LIT_HLSL
