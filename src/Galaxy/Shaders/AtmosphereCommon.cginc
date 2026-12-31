#ifndef GALAXY_ATMOSPHERE_COMMON_INCLUDED
#define GALAXY_ATMOSPHERE_COMMON_INCLUDED

// Shared by the screen atmosphere shader and the LUT baking shader.
// The medium model and LUT parameterisations follow:
//   S. Hillaire, "A Scalable and Production Ready Sky and Atmosphere
//   Rendering Technique", EGSR 2020, Sections 4-5;
//   E. Bruneton / F. Neyret, "Precomputed Atmospheric Scattering", EGSR 2008,
//   for the transmittance LUT parameterisation.

#ifndef GALAXY_PI
#define GALAXY_PI 3.14159265358979323846
#endif

float4 _RayleighScatter;
float4 _MieScatter;
float4 _MieAbsorb;
float4 _AbsorptionExtinction;
float _AbsorptionCenterKm;
float _AbsorptionHalfWidthKm;
float _ScaleHeightR;
float _ScaleHeightM;
float _PlanetRadiusKm;
float _AtmosphereRadiusKm;
float _KmPerUnit;
float _MieG;
float _Exposure;
float _GroundAlbedo;
float _MultiScatteringFactor;
float4 _SunColor;
float4 _GalaxySunPosition;
sampler2D _TransmittanceLut;
sampler2D _MultiScatLut;

struct AtmosphereMedium
{
    float3 scatteringRay;
    float3 scatteringMie;
    float3 scattering;
    float3 extinction;
};

AtmosphereMedium SampleAtmosphereMedium(float altitudeKm)
{
    float h = max(altitudeKm, 0.0);
    float densityR = exp(-h / max(_ScaleHeightR, 1e-4));
    float densityM = exp(-h / max(_ScaleHeightM, 1e-4));
    float densityO = 0.0;
    if (_AbsorptionHalfWidthKm > 1e-5)
    {
        densityO = saturate(1.0 - abs(h - _AbsorptionCenterKm) / _AbsorptionHalfWidthKm);
    }

    AtmosphereMedium m;
    m.scatteringRay = _RayleighScatter.rgb * densityR;
    m.scatteringMie = _MieScatter.rgb * densityM;
    m.scattering = m.scatteringRay + m.scatteringMie;
    m.extinction = m.scattering + _MieAbsorb.rgb * densityM +
        _AbsorptionExtinction.rgb * densityO;
    return m;
}

float RayleighPhase(float cosTheta)
{
    return 3.0 / (16.0 * GALAXY_PI) * (1.0 + cosTheta * cosTheta);
}

// Cornette-Shanks phase function from Hillaire 2020, Section 4.
float CornetteShanksPhase(float g, float cosTheta)
{
    float g2 = g * g;
    float numerator = (1.0 - g2) * (1.0 + cosTheta * cosTheta);
    float denominator = max(1.0 + g2 - 2.0 * g * cosTheta, 1e-5);
    return 3.0 / (8.0 * GALAXY_PI) * numerator /
        ((2.0 + g2) * pow(denominator, 1.5));
}

float UniformPhase()
{
    return 1.0 / (4.0 * GALAXY_PI);
}

// Distance to the nearest positive intersection, or -1 when there is no hit.
float RaySphereNearest(float3 ro, float3 rd, float radius)
{
    float b = dot(ro, rd);
    float c = dot(ro, ro) - radius * radius;
    float h = b * b - c;
    if (h < 0.0) return -1.0;
    h = sqrt(h);
    float t0 = -b - h;
    float t1 = -b + h;
    if (t0 < 0.0 && t1 < 0.0) return -1.0;
    if (t0 < 0.0) return t1;
    return t0;
}

float2 RaySphere(float3 ro, float3 rd, float radius)
{
    float b = dot(ro, rd);
    float c = dot(ro, ro) - radius * radius;
    float h = b * b - c;
    if (h < 0.0) return float2(1e9, -1e9);
    h = sqrt(h);
    return float2(-b - h, -b + h);
}

// Bruneton 2017 transmittance LUT parameterisation, also used by Hillaire 2020.
void UvToLutTransmittanceParams(float2 uv, out float viewHeight,
    out float viewZenithCosAngle)
{
    float bottom = _PlanetRadiusKm;
    float top = _AtmosphereRadiusKm;
    float H = sqrt(max(0.0, top * top - bottom * bottom));
    float rho = H * uv.y;
    viewHeight = sqrt(rho * rho + bottom * bottom);

    float dMin = top - viewHeight;
    float dMax = rho + H;
    float d = dMin + uv.x * (dMax - dMin);
    viewZenithCosAngle = d <= 0.0 ? 1.0 :
        (H * H - rho * rho - d * d) / (2.0 * viewHeight * d);
    viewZenithCosAngle = clamp(viewZenithCosAngle, -1.0, 1.0);
}

float2 LutTransmittanceParamsToUv(float viewHeight, float viewZenithCosAngle)
{
    float bottom = _PlanetRadiusKm;
    float top = _AtmosphereRadiusKm;
    float H = sqrt(max(0.0, top * top - bottom * bottom));
    float rho = sqrt(max(0.0, viewHeight * viewHeight - bottom * bottom));

    float discriminant = viewHeight * viewHeight *
        (viewZenithCosAngle * viewZenithCosAngle - 1.0) + top * top;
    float d = max(0.0, -viewHeight * viewZenithCosAngle + sqrt(max(0.0, discriminant)));
    float dMin = top - viewHeight;
    float dMax = rho + H;
    float xMu = (d - dMin) / max(dMax - dMin, 1e-5);
    float xR = rho / max(H, 1e-5);
    return float2(xMu, xR);
}

float3 SampleTransmittanceLut(float3 position, float3 sunDir)
{
    float height = length(position);
    float cosZenith = dot(position / max(height, 1e-5), sunDir);
    float2 uv = LutTransmittanceParamsToUv(height, cosZenith);
    return tex2Dlod(_TransmittanceLut, float4(saturate(uv), 0.0, 0.0)).rgb;
}

float3 SampleMultiScatteringLut(float3 position, float3 sunDir)
{
    float height = length(position);
    float cosZenith = dot(position / max(height, 1e-5), sunDir);
    float2 uv = float2(cosZenith * 0.5 + 0.5,
        (height - _PlanetRadiusKm) /
        max(_AtmosphereRadiusKm - _PlanetRadiusKm, 1e-5));
    return tex2Dlod(_MultiScatLut, float4(saturate(uv), 0.0, 0.0)).rgb;
}

float PlanetShadow(float3 position, float3 sunDir)
{
    float t = RaySphereNearest(position, sunDir,
        max(_PlanetRadiusKm - 0.01, 1e-3));
    return t >= 0.0 ? 0.0 : 1.0;
}

#endif
