#ifndef SORAJIMA_NOISE_INCLUDED
#define SORAJIMA_NOISE_INCLUDED

float Hash(float2 p)
{
    float3 q = frac(float3(p.xyx) * 0.1031);
    q += dot(q, q.yzx + 33.33);
    return frac((q.x + q.y) * q.z);
}

// 0〜1 のなめらかな乱数
float ValueNoise(float2 p)
{
    float2 cell = floor(p);
    float2 f = frac(p);
    f = f * f * (3 - 2 * f);
    return lerp(lerp(Hash(cell), Hash(cell + float2(1, 0)), f.x),
                lerp(Hash(cell + float2(0, 1)), Hash(cell + float2(1, 1)), f.x), f.y);
}

// 大きな模様に細かい模様を重ねた、雲のような 0〜1 の乱数
float Fbm(float2 p)
{
    float value = 0;
    float amplitude = 0.5;
    for (int i = 0; i < 5; i++)
    {
        value += ValueNoise(p) * amplitude;
        p = p * 2.03 + 17.1;
        amplitude *= 0.5;
    }
    return value / 0.96875;
}

#endif
