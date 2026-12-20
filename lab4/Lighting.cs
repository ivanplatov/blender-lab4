using System.Numerics;

namespace DepthMapLab4;

sealed class Lighting(Material material, Light settings, Vector3 view)
{
    // В JSON задано направление лучей. Для формул нужен вектор к источнику.
    readonly Vector3 light = -Vector3.Normalize(Configuration.ReadVector(settings.Direction, "light.direction"));
    readonly Vector3 color = Configuration.ReadVector(material.DiffuseColor, "reflection_model.diffuse_color");

    public Vector3 Shade(Vector3 normal, ReflectionModel model)
    {
        float nl = Vector3.Dot(normal, light);
        float nv = Vector3.Dot(normal, view);
        var ambient = color * settings.Ambient;
        if (nl <= 0 || nv <= 0) return ambient;
        nl = MathF.Min(nl, 1);
        nv = MathF.Min(nv, 1);

        var reflected = model switch
        {
            ReflectionModel.Lambert => color * nl,
            ReflectionModel.BlinnPhong => color * nl + new Vector3(Specular(normal)),
            ReflectionModel.OrenNayar => color * RoughDiffuse(nl, nv),
            _ => throw new ArgumentOutOfRangeException(nameof(model))
        };
        return ambient + reflected * settings.Intensity;
    }

    float Specular(Vector3 normal)
    {
        var half = light + view;
        if (half.LengthSquared() < 1e-12f) return 0;
        float nh = Math.Clamp(Vector3.Dot(normal, Vector3.Normalize(half)), 0, 1);
        return material.SpecularStrength * MathF.Pow(nh, material.Shininess);
    }

    float RoughDiffuse(float nl, float nv)
    {
        float variance = material.RoughnessRadians * material.RoughnessRadians;
        float a = 1 - 0.5f * variance / (variance + 0.33f);
        float b = 0.45f * variance / (variance + 0.09f);
        // Произведение max(0, cos(Δφ)) · sin(α) · tan(β) без расчёта углов.
        float azimuthTerm = MathF.Max(0, Vector3.Dot(light, view) - nl * nv);
        return nl * (a + b * azimuthTerm / MathF.Max(nl, nv));
    }
}
