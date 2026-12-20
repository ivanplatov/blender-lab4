using System.IO;
using System.Numerics;
using System.Text;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace DepthMapLab4;

static class Program
{
    [STAThread]
    static int Main(string[] args)
    {
        Console.OutputEncoding = Encoding.UTF8;
        try
        {
            if (args.Length > 3 || (args.Length == 2 && args[1] != "--export-only") ||
                (args.Length == 3 && args[1] != "--capture"))
                throw new ArgumentException("Запуск: [config.json] [--export-only | --capture <папка>]");

            string path = args.Length == 0 ? "config.json" : args[0];
            var configuration = Configuration.Load(path);
            var map = DepthMap.Read(configuration.Input.FileName);
            var mesh = Mesh.Build(map);
            MeshExport.Write(mesh, configuration.Output);
            Console.WriteLine($"Карта: {map.Width} × {map.Height}. Вершины: {mesh.Vertices.Length}. Треугольники: {mesh.Faces.Length}.");
            Console.WriteLine($"Экспорт: {configuration.Output.FileName}");

            if (args.Length == 2) return 0;
            var viewer = new Viewer(configuration, map, mesh);
            if (args.Length == 3)
            {
                viewer.Capture(args[2]);
                return 0;
            }

            var application = new Application();
            return application.Run(new Window
            {
                Title = "Карта глубины — ЛР № 4, вариант 8",
                Content = viewer.Content,
                Width = 1040, Height = 785,
                MinWidth = 640, MinHeight = 475,
                WindowStartupLocation = WindowStartupLocation.CenterScreen
            });
        }
        catch (Exception error) when (error is IOException or InvalidDataException or ArgumentException or JsonException or UnauthorizedAccessException)
        {
            Console.Error.WriteLine($"Ошибка: {error.Message}");
            return 1;
        }
    }
}

sealed class Viewer
{
    static readonly string[] ModelNames = ["Ламберта", "Фонга–Блинна", "Орена–Найяра"];
    static readonly string[] ModelFiles = ["lambert", "blinn-phong", "oren-nayar"];

    readonly Configuration configuration;
    readonly Rasterizer rasterizer;
    readonly Image image = new() { Stretch = Stretch.Uniform };
    readonly Canvas canvas = new() { ClipToBounds = true, Background = new SolidColorBrush(Color.FromRgb(21, 30, 40)) };
    readonly ComboBox models = new() { Width = 170, ItemsSource = ModelNames };
    readonly ComboBox angles = new() { Width = 145, ItemsSource = new[] { "Из JSON", "Фронтальный", "Под углом" } };
    readonly TextBlock parameters = new() { Foreground = Brushes.DarkSlateGray, TextWrapping = TextWrapping.Wrap };
    readonly Vector3 cameraOffset;

    public DockPanel Content { get; } = new()
    {
        Background = new SolidColorBrush(Color.FromRgb(245, 248, 251)),
        Margin = new Thickness(0)
    };

    public Viewer(Configuration configuration, DepthMap map, Mesh mesh)
    {
        this.configuration = configuration;
        rasterizer = new Rasterizer(mesh, configuration);
        cameraOffset = Configuration.ReadVector(configuration.Camera.PositionOffset, "camera.position_offset");

        var controls = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 10, 0, 0) };
        AddControl(controls, "Модель отражения", models);
        AddControl(controls, "Ракурс", angles);
        string info = $"Вариант 8   ·   Карта {map.Width} × {map.Height}   ·   {mesh.Vertices.Length:N0} вершин   ·   {mesh.Faces.Length:N0} треугольников";
        var header = new StackPanel { Margin = new Thickness(18, 12, 18, 12) };
        header.Children.Add(new TextBlock { Text = "Поверхность по карте глубины", FontSize = 23, FontWeight = FontWeights.SemiBold });
        header.Children.Add(new TextBlock { Text = info, Foreground = Brushes.DarkSlateGray });
        header.Children.Add(controls);
        DockPanel.SetDock(header, Dock.Top);
        Content.Children.Add(header);
        parameters.Margin = new Thickness(18, 6, 18, 10);
        DockPanel.SetDock(parameters, Dock.Bottom);
        Content.Children.Add(parameters);
        canvas.Margin = new Thickness(18, 0, 18, 0);
        canvas.Children.Add(image);
        canvas.SizeChanged += (_, e) =>
        {
            image.Width = e.NewSize.Width;
            image.Height = e.NewSize.Height;
        };
        Content.Children.Add(canvas);

        models.SelectedIndex = (int)configuration.ReflectionModel.Name;
        angles.SelectedIndex = 0;
        models.SelectionChanged += (_, _) => UpdateFrame();
        angles.SelectionChanged += (_, _) => UpdateFrame();
        UpdateFrame();
    }

    public void Capture(string directory)
    {
        Directory.CreateDirectory(directory);
        var size = new Size(1000, 745);
        Content.Measure(size);
        Content.Arrange(new Rect(size));
        for (int i = 0; i < ModelNames.Length; i++)
        {
            models.SelectedIndex = i;
            Content.UpdateLayout();
            var capture = new RenderTargetBitmap((int)size.Width, (int)size.Height, 96, 96, PixelFormats.Pbgra32);
            capture.Render(Content);
            var png = new PngBitmapEncoder();
            png.Frames.Add(BitmapFrame.Create(capture));
            using var stream = File.Create(Path.Combine(directory, ModelFiles[i] + ".png"));
            png.Save(stream);
        }
    }

    void UpdateFrame()
    {
        var model = (ReflectionModel)models.SelectedIndex;
        var offset = angles.SelectedIndex switch
        {
            1 => Vector3.UnitZ,
            2 => new Vector3(1.0f, 0.5f, 1.4f),
            _ => cameraOffset
        };
        image.Source = rasterizer.Render(model, offset);
        var mat = configuration.ReflectionModel;
        var light = configuration.Light;
        var dir = light.Direction;
        string extra = model switch
        {
            ReflectionModel.BlinnPhong => FormattableString.Invariant($"   ·   kₛ = {mat.SpecularStrength}, n = {mat.Shininess}"),
            ReflectionModel.OrenNayar => FormattableString.Invariant($"   ·   σ = {mat.RoughnessRadians} рад"),
            _ => ""
        };
        parameters.Text = FormattableString.Invariant($"Лучи: ({dir[0]}, {dir[1]}, {dir[2]})   ·   Интенсивность: {light.Intensity}   ·   Фон: {light.Ambient}") + extra;
    }

    static void AddControl(StackPanel row, string label, ComboBox control)
    {
        var caption = new Label
        {
            Content = label,
            Target = control,
            Padding = new Thickness(0, 2, 8, 2),
            VerticalAlignment = VerticalAlignment.Center
        };
        row.Children.Add(caption);
        control.Margin = new Thickness(0, 0, 18, 0);
        row.Children.Add(control);
    }
}
