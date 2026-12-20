using System;
using System.Collections.Generic;
using System.IO;
using System.Globalization;
using OpenTK.Graphics.OpenGL;
using OpenTK.Mathematics;
using OpenTK.Windowing.Common;
using OpenTK.Windowing.Desktop;

namespace DepthMapLab
{
    class Program
    {
        static void Main(string[] args)
        {
            string inputPath = "DepthMap_8.dat";
            string outputPath = "output_8.ply";

            if (!File.Exists(inputPath))
            {
                Console.WriteLine($"ОШИБКА: Файл {inputPath} не найден!");
                return;
            }

            Console.WriteLine("Загрузка карты глубины...");
            double height, width;
            double[] data;

            using (var reader = new BinaryReader(File.OpenRead(inputPath)))
            {
                height = reader.ReadDouble();
                width = reader.ReadDouble();

                // Проверка на адекватность размеров (если прочиталось как мусор)
                if (width > 10000 || height > 10000 || width <= 0 || height <= 0)
                {
                    Console.WriteLine($"ВНИМАНИЕ: Размеры выглядят странно ({width} x {height}). Возможно, они записаны как int, а не double!");
                }

                int totalPoints = (int)(width * height);
                data = new double[totalPoints];
                for (int i = 0; i < totalPoints; i++)
                {
                    data[i] = reader.ReadDouble();
                }
            }

            Console.WriteLine($"Успешно прочитано: {width} x {height}");

            // 2. Построение сетки
            Console.WriteLine("Построение 3D-сетки...");
            var vertices = new List<float>();
            var indices = new List<uint>();
            var vertexMap = new int[(int)height, (int)width];

            for (int y = 0; y < height; y++)
                for (int x = 0; x < width; x++)
                    vertexMap[y, x] = -1;

            // Создаем вершины
            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    double depth = data[y * (int)width + x];
                    if (depth <= 0.0001) continue; // Пропускаем нули (фон)

                    vertexMap[y, x] = vertices.Count / 3;
                    vertices.Add(x);       // X
                    vertices.Add(-y);      // Y (инвертируем для правильного вида)
                    vertices.Add((float)depth); // Z
                }
            }

            // Создаем треугольники (грани)
            for (int y = 0; y < height - 1; y++)
            {
                for (int x = 0; x < width - 1; x++)
                {
                    int i00 = vertexMap[y, x];
                    int i10 = vertexMap[y, x + 1];
                    int i01 = vertexMap[y + 1, x];
                    int i11 = vertexMap[y + 1, x + 1];

                    if (i00 != -1 && i10 != -1 && i01 != -1)
                    {
                        indices.Add((uint)i00); indices.Add((uint)i10); indices.Add((uint)i01);
                    }
                    if (i10 != -1 && i11 != -1 && i01 != -1)
                    {
                        indices.Add((uint)i10); indices.Add((uint)i11); indices.Add((uint)i01);
                    }
                }
            }

            Console.WriteLine($"Создано вершин: {vertices.Count / 3}, треугольников: {indices.Count / 3}");

            // 3. Экспорт в .ply
            Console.WriteLine("Экспорт в .ply...");
            using (var sw = new StreamWriter(outputPath))
            {
                sw.WriteLine("ply");
                sw.WriteLine("format ascii 1.0");
                sw.WriteLine($"element vertex {vertices.Count / 3}");
                sw.WriteLine("property float x");
                sw.WriteLine("property float y");
                sw.WriteLine("property float z");
                sw.WriteLine($"element face {indices.Count / 3}");
                sw.WriteLine("property list uchar int vertex_indices");
                sw.WriteLine("end_header");

                for (int i = 0; i < vertices.Count; i += 3)
                {
                    sw.WriteLine(string.Format(CultureInfo.InvariantCulture, "{0} {1} {2}", vertices[i], vertices[i + 1], vertices[i + 2]));
                }
                for (int i = 0; i < indices.Count; i += 3)
                {
                    sw.WriteLine($"3 {indices[i]} {indices[i + 1]} {indices[i + 2]}");
                }
            }
            Console.WriteLine($"Файл {outputPath} успешно сохранен!");

            // 4. Визуализация через OpenGL
            var gameSettings = new GameWindowSettings { UpdateFrequency = 60.0 };
            var nativeSettings = new NativeWindowSettings
            {
                Size = new Vector2i(1024, 768),
                Title = "Depth Map Viewer - Variant 8",
                APIVersion = new Version(3, 3),
                Profile = ContextProfile.Any,
                Flags = ContextFlags.ForwardCompatible
            };

            using var window = new ViewerWindow(vertices, indices, width, height, gameSettings, nativeSettings);
            window.Run();
        }
    }

    public class ViewerWindow : GameWindow
    {
        private int _vao, _vbo, _ebo;
        private int _shaderProgram;
        private float _rotation = 0f;
        private float _scale;
        private Vector3 _center;

        private float[] _vertices;
        private uint[] _indices;

        public ViewerWindow(List<float> vertices, List<uint> indices, double width, double height, GameWindowSettings gameSettings, NativeWindowSettings nativeSettings) : base(gameSettings, nativeSettings)
        {
            _vertices = vertices.ToArray();
            _indices = indices.ToArray();

            // Вычисляем центр и масштаб, чтобы модель влезла в экран
            float minX = float.MaxValue, maxX = float.MinValue;
            float minY = float.MaxValue, maxY = float.MinValue;
            float minZ = float.MaxValue, maxZ = float.MinValue;

            for (int i = 0; i < _vertices.Length; i += 3)
            {
                minX = Math.Min(minX, _vertices[i]); maxX = Math.Max(maxX, _vertices[i]);
                minY = Math.Min(minY, _vertices[i + 1]); maxY = Math.Max(maxY, _vertices[i + 1]);
                minZ = Math.Min(minZ, _vertices[i + 2]); maxZ = Math.Max(maxZ, _vertices[i + 2]);
            }

            _center = new Vector3((minX + maxX) / 2, (minY + maxY) / 2, (minZ + maxZ) / 2);

            // Подбираем масштаб, чтобы модель была ~200 единиц в ширину
            float maxSize = Math.Max(maxX - minX, Math.Max(maxY - minY, maxZ - minZ));
            _scale = 200f / (maxSize == 0 ? 1 : maxSize);
        }

        protected override void OnLoad()
        {
            base.OnLoad();
            GL.ClearColor(0.15f, 0.15f, 0.2f, 1f);
            GL.Enable(EnableCap.DepthTest);

            string vertexShader = @"
                #version 330 core
                layout (location = 0) in vec3 aPos;
                uniform mat4 model;
                uniform mat4 view;
                uniform mat4 projection;
                out vec3 fragColor;
                void main()
                {
                    gl_Position = projection * view * model * vec4(aPos, 1.0);
                    fragColor = vec3(0.4, 0.8, 1.0); // Голубой цвет
                }";
            string fragmentShader = @"
                #version 330 core
                in vec3 fragColor;
                out vec4 FragColor;
                void main() { FragColor = vec4(fragColor, 1.0); }";

            int vs = GL.CreateShader(ShaderType.VertexShader);
            GL.ShaderSource(vs, vertexShader); GL.CompileShader(vs);

            int fs = GL.CreateShader(ShaderType.FragmentShader);
            GL.ShaderSource(fs, fragmentShader); GL.CompileShader(fs);

            _shaderProgram = GL.CreateProgram();
            GL.AttachShader(_shaderProgram, vs);
            GL.AttachShader(_shaderProgram, fs);
            GL.LinkProgram(_shaderProgram);

            _vao = GL.GenVertexArray();
            GL.BindVertexArray(_vao);

            _vbo = GL.GenBuffer();
            GL.BindBuffer(BufferTarget.ArrayBuffer, _vbo);
            GL.BufferData(BufferTarget.ArrayBuffer, _vertices.Length * sizeof(float), _vertices, BufferUsageHint.StaticDraw);

            _ebo = GL.GenBuffer();
            GL.BindBuffer(BufferTarget.ElementArrayBuffer, _ebo);
            GL.BufferData(BufferTarget.ElementArrayBuffer, _indices.Length * sizeof(uint), _indices, BufferUsageHint.StaticDraw);

            GL.VertexAttribPointer(0, 3, VertexAttribPointerType.Float, false, 3 * sizeof(float), 0);
            GL.EnableVertexAttribArray(0);
        }

        protected override void OnRenderFrame(FrameEventArgs args)
        {
            base.OnRenderFrame(args);
            GL.Clear(ClearBufferMask.ColorBufferBit | ClearBufferMask.DepthBufferBit);
            GL.UseProgram(_shaderProgram);

            _rotation += 0.01f;

            var model = Matrix4.CreateTranslation(-_center) * Matrix4.CreateScale(_scale) * Matrix4.CreateRotationY(_rotation);
            var view = Matrix4.LookAt(new Vector3(0, 0, 400), Vector3.Zero, Vector3.UnitY);
            var projection = Matrix4.CreatePerspectiveFieldOfView(MathHelper.DegreesToRadians(45f), (float)Size.X / Size.Y, 0.1f, 2000f);

            GL.UniformMatrix4(GL.GetUniformLocation(_shaderProgram, "model"), false, ref model);
            GL.UniformMatrix4(GL.GetUniformLocation(_shaderProgram, "view"), false, ref view);
            GL.UniformMatrix4(GL.GetUniformLocation(_shaderProgram, "projection"), false, ref projection);

            GL.BindVertexArray(_vao);
            GL.DrawElements(PrimitiveType.Triangles, _indices.Length, DrawElementsType.UnsignedInt, 0);

            SwapBuffers();
        }
    }
}