using System.IO;
using System.Numerics;

namespace DepthMapLab4;

sealed record DepthMap(int Width, int Height, double[] Depths)
{
    public static DepthMap Read(string path)
    {
        using var reader = new BinaryReader(File.OpenRead(path));
        int height = ReadSize(reader);
        int width = ReadSize(reader);
        long count = (long)width * height;
        if (count > Array.MaxLength || reader.BaseStream.Length != (2 + count) * sizeof(double))
            throw new InvalidDataException("Размер файла не совпадает с размерами карты глубины.");

        var depths = new double[(int)count];
        for (int i = 0; i < depths.Length; i++)
        {
            double depth = reader.ReadDouble();
            if (!double.IsFinite(depth) || Math.Abs(depth) > 1e10)
                throw new InvalidDataException($"Недопустимая глубина в элементе {i}.");
            depths[i] = depth;
        }
        return new DepthMap(width, height, depths);
    }

    static int ReadSize(BinaryReader reader)
    {
        double value = reader.ReadDouble();
        if (!double.IsFinite(value) || value < 1 || value > int.MaxValue || value != Math.Truncate(value))
            throw new InvalidDataException("Высота и ширина должны быть положительными целыми числами.");
        return (int)value;
    }
}

readonly record struct Triangle(int A, int B, int C);

sealed record Mesh(Vector3[] Vertices, Triangle[] Faces, Vector3[] Normals)
{
    public static Mesh Build(DepthMap map)
    {
        var vertices = new List<Vector3>();
        var faces = new List<Triangle>();
        var index = new int[map.Depths.Length];
        Array.Fill(index, -1);

        for (int y = 0; y < map.Height; y++)
        for (int x = 0; x < map.Width; x++)
        {
            int pixel = y * map.Width + x;
            double depth = map.Depths[pixel];
            if (depth == 0) continue;
            index[pixel] = vertices.Count;
            vertices.Add(new Vector3(x, -y, (float)depth));
        }

        for (int y = 0; y < map.Height - 1; y++)
        for (int x = 0; x < map.Width - 1; x++)
        {
            int cell = y * map.Width + x;
            int a = index[cell], b = index[cell + 1];
            int c = index[cell + map.Width], d = index[cell + map.Width + 1];
            // Сохраняем диагональ из ЛР 3, разворачиваем обход граней к +Z.
            if (a >= 0 && b >= 0 && c >= 0) faces.Add(new Triangle(a, c, b));
            if (b >= 0 && c >= 0 && d >= 0) faces.Add(new Triangle(b, c, d));
        }

        if (faces.Count == 0)
            throw new InvalidDataException("На карте недостаточно соседних точек для построения оболочки.");

        var normals = new Vector3[vertices.Count];
        foreach (var face in faces)
        {
            var cross = Vector3.Cross(vertices[face.B] - vertices[face.A], vertices[face.C] - vertices[face.A]);
            normals[face.A] += cross;
            normals[face.B] += cross;
            normals[face.C] += cross;
        }
        for (int i = 0; i < normals.Length; i++)
            normals[i] = normals[i] == Vector3.Zero ? Vector3.UnitZ : Vector3.Normalize(normals[i]);

        return new Mesh(vertices.ToArray(), faces.ToArray(), normals);
    }
}
