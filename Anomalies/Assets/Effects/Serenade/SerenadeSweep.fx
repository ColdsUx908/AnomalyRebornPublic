float4x4 uTransform;
float2 uSweepState;

texture uNoise;

sampler uNoiseSampler : register(s0) = sampler_state
{
    Texture = <uNoise>;
    AddressU = Clamp;
    AddressV = Clamp;
    MinFilter = Linear;
    MagFilter = Linear;
};

struct TrailInput
{
    float4 Position : POSITION0;
    float4 Color : COLOR0;
    float2 UV : TEXCOORD0;
};

struct TrailVertex
{
    float4 Position : POSITION0;
    float4 Color : COLOR0;
    float2 UV : TEXCOORD0;
    float2 State : TEXCOORD1;
};

TrailVertex Transform(TrailInput input)
{
    TrailVertex output;
    output.Position = mul(input.Position, uTransform);
    output.Color = input.Color;
    output.UV = input.UV;
    output.State = uSweepState;
    return output;
}

float4 Main(TrailVertex input) : COLOR0
{
    float along = input.UV.x;
    float across = input.UV.y;
    float age = input.State.x;
    float finish = input.State.y;

    // Face the bright top of the texture toward the cutting edge.
    float inward = 1.0 - across;
    float2 strokeUV = float2(0.16 + along * 0.82, 0.07 + inward * 0.65);
    float2 fiberUV = float2(0.34 + along * 0.60 - age * 0.43, 0.12 + inward * 0.46);
    float2 wakeUV = float2(0.18 + along * 0.77 - age * 0.31, 0.20 + inward * 0.67);
    float stroke = tex2D(uNoiseSampler, strokeUV).r;
    float fibers = tex2D(uNoiseSampler, fiberUV).r;
    float turbulence = tex2D(uNoiseSampler, wakeUV).r;

    float taper = smoothstep(0.0, 0.27, along) * (1.0 - smoothstep(0.965, 1.0, along));
    float radial = smoothstep(0.0, 0.21, across) * (1.0 - smoothstep(0.94, 1.0, across));
    float coverage = taper * radial * input.Color.a;
    float body = smoothstep(0.10, 0.79, stroke) * (0.33 + fibers * 0.67);
    float wake = turbulence * (0.18 + finish * 0.49) * (1.0 - smoothstep(0.69, 0.86, across));
    float rim = 1.0 - smoothstep(0.02, 0.12, abs(across - 0.88));
    rim *= 0.37 * smoothstep(0.18, 0.85, along) + 0.73 * stroke;
    float strands = fibers * stroke * smoothstep(0.33, 0.83, across);
    float3 blue = float3(0.07, 0.33, 0.83);
    float3 cyan = float3(0.15, 0.81, 1.0);
    float3 ice = float3(0.77, 0.97, 1.0);
    float3 light = blue * (body * 0.56 + wake) + cyan * strands * (0.45 + 0.27 * finish) + ice * rim * 0.96;
    return float4(light * coverage, saturate(body * 0.36 + wake * 0.22) * coverage);
}

technique Technique1
{
    pass Pass0
    {
        VertexShader = compile vs_3_0 Transform();
        PixelShader = compile ps_3_0 Main();
    }
}
