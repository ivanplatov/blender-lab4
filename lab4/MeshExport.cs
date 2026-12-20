using System.IO;
using System.Numerics;

namespace DepthMapLab4;

static class MeshExport
{
    public static void Write(Mesh mesh, FileOutput output)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(output.FileName)!);
        using var writer = new StreamWriter(output.FileName);
        switch (output.Format)
        {
            case MeshFormat.Ply: WritePly(writer, mesh); break;
            case MeshFormat.Obj: WriteObj(writer, mesh); break;
            case MeshFormat.Stl: WriteStl(writer, mesh); break;
            default: throw new InvalidDataException("Формат экспорта не поддерживается.");
        }
    }

    static void WritePly(StreamWriter writer, Mesh mesh)
    {
        writer.WriteLine("ply");
        writer.WriteLine("format ascii 1.0");
        writer.WriteLine(FormattableString.Invariant($"element vertex {mesh.Vertices.Length}"));
        writer.WriteLine("property float x\nproperty float y\nproperty float z");
        writer.WriteLine("property float nx\nproperty float ny\nproperty float nz");
        writer.WriteLine(FormattableString.Invariant($"element face {mesh.Faces.Length}"));
        writer.WriteLine("property list uchar int vertex_indices");
        writer.WriteLine("end_header");
        for (int i = 0; i < mesh.Vertices.Length; i++)
            writer.WriteLine($"{Coordinates(mesh.Vertices[i])} {Coordinates(mesh.Normals[i])}");
        foreach (var face in mesh.Faces)
            writer.WriteLine(FormattableString.Invariant($"3 {face.A} {face.B} {face.C}"));
    }

    static void WriteObj(StreamWriter writer, Mesh mesh)
    {
        foreach (var vertex in mesh.Vertices) writer.WriteLine($"v {Coordinates(vertex)}");
        foreach (var normal in mesh.Normals) writer.WriteLine($"vn {Coordinates(normal)}");
        writer.WriteLine("s 1");
        foreach (var (a, b, c) in mesh.Faces)
            writer.WriteLine(FormattableString.Invariant($"f {a + 1}//{a + 1} {b + 1}//{b + 1} {c + 1}//{c + 1}"));
    }

    static void WriteStl(StreamWriter writer, Mesh mesh)
    {
        writer.WriteLine("solid depth_map");
        foreach (var (a, b, c) in mesh.Faces)
        {
            var p = mesh.Vertices[a];
            var q = mesh.Vertices[b];
            var r = mesh.Vertices[c];
            var normal = Vector3.Normalize(Vector3.Cross(q - p, r - p));
            writer.WriteLine($"  facet normal {Coordinates(normal)}");
            writer.WriteLine("    outer loop");
            writer.WriteLine($"      vertex {Coordinates(p)}");
            writer.WriteLine($"      vertex {Coordinates(q)}");
            writer.WriteLine($"      vertex {Coordinates(r)}");
            writer.WriteLine("    endloop");
            writer.WriteLine("  endfacet");
        }
        writer.WriteLine("endsolid depth_map");
    }

    static string Coordinates(Vector3 point) =>
        FormattableString.Invariant($"{point.X:R} {point.Y:R} {point.Z:R}");
}
