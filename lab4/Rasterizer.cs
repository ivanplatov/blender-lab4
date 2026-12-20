using System.Numerics;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace DepthMapLab4;

sealed class Rasterizer(Mesh mesh, Configuration config)
{
    public BitmapSource Render(ReflectionModel model, Vector3 cameraOffset)
    {
        int width = config.Camera.Width;
        int height = config.Camera.Height;
        var towardEye = Vector3.Normalize(cameraOffset);
        var points = Project(towardEye, width, height);
        var shader = new Lighting(config.ReflectionModel, config.Light, towardEye);
        var pixels = new uint[width * height];
        var zBuffer = new float[pixels.Length];
        Array.Fill(pixels, 0xFF151E28u);
        Array.Fill(zBuffer, float.NegativeInfinity);

        foreach (var (a, b, c) in mesh.Faces)
        {
            var p = points[a];
            var q = points[b];
            var r = points[c];
            float area = Edge(p, q, r.X, r.Y);
            if (MathF.Abs(area) < 1e-6f) continue;

            int left = Math.Max(0, (int)MathF.Floor(MathF.Min(p.X, MathF.Min(q.X, r.X))));
            int right = Math.Min(width - 1, (int)MathF.Ceiling(MathF.Max(p.X, MathF.Max(q.X, r.X))));
            int top = Math.Max(0, (int)MathF.Floor(MathF.Min(p.Y, MathF.Min(q.Y, r.Y))));
            int bottom = Math.Min(height - 1, (int)MathF.Ceiling(MathF.Max(p.Y, MathF.Max(q.Y, r.Y))));

            for (int y = top; y <= bottom; y++)
            for (int x = left; x <= right; x++)
            {
                float wa = Edge(q, r, x + 0.5f, y + 0.5f) / area;
                float wb = Edge(r, p, x + 0.5f, y + 0.5f) / area;
                float wc = Edge(p, q, x + 0.5f, y + 0.5f) / area;
                if (wa < -1e-6f || wb < -1e-6f || wc < -1e-6f) continue;
                int i = y * width + x;
                float depth = wa * p.Z + wb * q.Z + wc * r.Z;
                if (depth <= zBuffer[i]) continue;

                zBuffer[i] = depth;
                var normal = Vector3.Normalize(wa * mesh.Normals[a] + wb * mesh.Normals[b] + wc * mesh.Normals[c]);
                pixels[i] = ToPixel(shader.Shade(normal, model));
            }
        }

        return BitmapSource.Create(width, height, 96, 96, PixelFormats.Bgra32, null, pixels, width * sizeof(uint));
    }

    Vector3[] Project(Vector3 towardEye, int width, int height)
    {
        var referenceUp = MathF.Abs(Vector3.Dot(towardEye, Vector3.UnitY)) > 0.99f
            ? Vector3.UnitZ : Vector3.UnitY;
        var right = Vector3.Normalize(Vector3.Cross(referenceUp, towardEye));
        var up = Vector3.Cross(towardEye, right);
        var points = new Vector3[mesh.Vertices.Length];
        var min = new Vector3(float.PositiveInfinity);
        var max = new Vector3(float.NegativeInfinity);
        var origin = mesh.Vertices[0];
        for (int i = 0; i < points.Length; i++)
        {
            var vertex = mesh.Vertices[i] - origin;
            var point = new Vector3(Vector3.Dot(vertex, right), Vector3.Dot(vertex, up), Vector3.Dot(vertex, towardEye));
            points[i] = point;
            min = Vector3.Min(min, point);
            max = Vector3.Max(max, point);
        }
        var center = (min + max) / 2;
        var size = max - min;
        float scale = 0.88f * MathF.Min(width / MathF.Max(size.X, 1e-6f), height / MathF.Max(size.Y, 1e-6f));
        for (int i = 0; i < points.Length; i++)
        {
            var point = points[i] - center;
            points[i] = new Vector3(width / 2f + scale * point.X, height / 2f - scale * point.Y, point.Z);
        }
        return points;
    }

    static float Edge(Vector3 a, Vector3 b, float x, float y) =>
        (b.X - a.X) * (y - a.Y) - (b.Y - a.Y) * (x - a.X);

    static uint ToPixel(Vector3 linear) =>
        0xFF000000u | (Channel(linear.X) << 16) | (Channel(linear.Y) << 8) | Channel(linear.Z);

    static uint Channel(float value)
    {
        value = Math.Clamp(value, 0, 1);
        float srgb = value <= 0.0031308f ? 12.92f * value : 1.055f * MathF.Pow(value, 1 / 2.4f) - 0.055f;
        return (uint)MathF.Round(srgb * 255);
    }
}
