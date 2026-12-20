using System.IO;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace DepthMapLab4;

enum ReflectionModel { Lambert, BlinnPhong, OrenNayar }
enum MeshFormat { Ply, Obj, Stl }

sealed record FileInput(string FileName);
sealed record FileOutput(string FileName, MeshFormat Format);
sealed record Material(ReflectionModel Name, float[] DiffuseColor, float SpecularStrength,
    float Shininess, float RoughnessRadians);
sealed record Light(float[] Direction, float Intensity, float Ambient);
sealed record Camera(float[] PositionOffset, int Width, int Height);

sealed record Configuration(FileInput Input, FileOutput Output, Material ReflectionModel, Light Light, Camera Camera)
{
    public static Configuration Load(string path)
    {
        var options = new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
            RespectRequiredConstructorParameters = true
        };
        options.Converters.Add(new JsonStringEnumConverter(JsonNamingPolicy.SnakeCaseLower, allowIntegerValues: false));
        var config = JsonSerializer.Deserialize<Configuration>(File.ReadAllText(path), options)
            ?? throw new InvalidDataException("Пустая конфигурация.");
        if (config.Input is null || config.Output is null || config.ReflectionModel is null ||
            config.Light is null || config.Camera is null)
            throw new InvalidDataException("В JSON обязательны input, output, reflection_model, light и camera.");

        var basePath = Path.GetDirectoryName(Path.GetFullPath(path))!;
        var inputPath = Resolve(config.Input.FileName, basePath, "input");
        var outputPath = Resolve(config.Output.FileName, basePath, "output");
        if (!Path.GetExtension(outputPath).Equals("." + config.Output.Format, StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("Расширение файла должно соответствовать output.format.");
        if (inputPath.Equals(outputPath, StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("Входной и выходной файлы должны различаться.");

        var material = config.ReflectionModel;
        var diffuse = ReadVector(material.DiffuseColor, "reflection_model.diffuse_color");
        if (!InRange(diffuse.X, 0, 1) || !InRange(diffuse.Y, 0, 1) || !InRange(diffuse.Z, 0, 1) ||
            !InRange(material.SpecularStrength, 0, 1) || !InRange(material.Shininess, 1, 512) ||
            !InRange(material.RoughnessRadians, 0, MathF.PI / 2))
            throw new InvalidDataException("Некорректные параметры материала.");

        CheckDirection(config.Light.Direction, "light.direction");
        CheckDirection(config.Camera.PositionOffset, "camera.position_offset");
        if (!InRange(config.Light.Intensity, 0, 10) || !InRange(config.Light.Ambient, 0, 1) ||
            config.Camera.Width is < 64 or > 2048 || config.Camera.Height is < 64 or > 2048)
            throw new InvalidDataException("Некорректная освещённость или размер холста.");

        return config with
        {
            Input = config.Input with { FileName = inputPath },
            Output = config.Output with { FileName = outputPath }
        };
    }

    public static Vector3 ReadVector(float[]? values, string name)
    {
        if (values is not { Length: 3 } || !values.All(float.IsFinite))
            throw new InvalidDataException($"Поле {name} должно содержать три конечных числа.");
        return new Vector3(values[0], values[1], values[2]);
    }

    static void CheckDirection(float[]? values, string name)
    {
        float length = ReadVector(values, name).LengthSquared();
        if (!float.IsFinite(length) || length < 1e-12f)
            throw new InvalidDataException($"Поле {name} должно задавать ненулевое направление.");
    }

    static string Resolve(string? fileName, string basePath, string name)
    {
        if (string.IsNullOrWhiteSpace(fileName))
            throw new InvalidDataException($"Укажите {name}.file_name.");
        return Path.GetFullPath(fileName, basePath);
    }

    static bool InRange(float value, float min, float max) => value >= min && value <= max;
}
