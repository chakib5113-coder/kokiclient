using System.IO;
using System.Net.Http;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Media.Media3D;

namespace KOKI.Launcher;

/// <summary>
/// Lightweight WPF skin viewer. Drag to rotate the avatar and use the wheel to zoom.
/// The skin texture is downloaded only from Minecraft's texture host.
/// </summary>
public sealed class SkinViewer3D : UserControl
{
    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(20) };

    private readonly PerspectiveCamera _camera;
    private readonly Model3DGroup _scene = new();
    private readonly Model3DGroup _character = new();
    private readonly AxisAngleRotation3D _yaw = new(new Vector3D(0, 1, 0), -22);
    private readonly AxisAngleRotation3D _pitch = new(new Vector3D(1, 0, 0), 0);
    private Point _lastPointer;
    private bool _dragging;

    public SkinViewer3D()
    {
        _camera = new PerspectiveCamera
        {
            Position = new Point3D(0, 1.02, 4.2),
            LookDirection = new Vector3D(0, 0, -1),
            UpDirection = new Vector3D(0, 1, 0),
            FieldOfView = 38
        };

        _scene.Children.Add(new AmbientLight(Color.FromRgb(190, 190, 190)));
        _scene.Children.Add(new DirectionalLight(Colors.White, new Vector3D(-1, -1, -2)));
        _scene.Children.Add(_character);

        var transforms = new Transform3DGroup();
        transforms.Children.Add(new RotateTransform3D(_yaw, new Point3D(0, 1, 0)));
        transforms.Children.Add(new RotateTransform3D(_pitch, new Point3D(0, 1, 0)));
        _character.Transform = transforms;

        var viewport = new Viewport3D
        {
            Camera = _camera,
            ClipToBounds = true,
            IsHitTestVisible = true
        };
        viewport.Children.Add(new ModelVisual3D { Content = _scene });

        var container = new Grid
        {
            Background = Brushes.Transparent,
            ClipToBounds = true
        };
        container.Children.Add(viewport);
        Content = container;

        viewport.MouseLeftButtonDown += (_, e) =>
        {
            _dragging = true;
            _lastPointer = e.GetPosition(viewport);
            viewport.CaptureMouse();
            Cursor = Cursors.SizeAll;
        };
        viewport.MouseLeftButtonUp += (_, _) =>
        {
            _dragging = false;
            viewport.ReleaseMouseCapture();
            Cursor = Cursors.Hand;
        };
        viewport.MouseMove += (_, e) =>
        {
            if (!_dragging || !viewport.IsMouseCaptured)
                return;

            var current = e.GetPosition(viewport);
            _yaw.Angle += (current.X - _lastPointer.X) * 0.8;
            _pitch.Angle = Math.Clamp(
                _pitch.Angle + (current.Y - _lastPointer.Y) * 0.45, -22, 22);
            _lastPointer = current;
        };
        viewport.MouseWheel += (_, e) =>
        {
            _camera.FieldOfView = Math.Clamp(
                _camera.FieldOfView - e.Delta / 120d * 2.5, 25, 58);
        };

        Cursor = Cursors.Hand;
        ToolTip = "اسحب بالزر الأيسر لتدوير السكن، واستخدم عجلة الفأرة للتقريب.";
    }

    public async Task LoadSkinAsync(
        string textureUrl,
        bool slimModel,
        CancellationToken cancellationToken = default)
    {
        if (!Uri.TryCreate(textureUrl, UriKind.Absolute, out var uri) ||
            (uri.Scheme != Uri.UriSchemeHttps && uri.Scheme != Uri.UriSchemeHttp) ||
            !string.Equals(uri.Host, "textures.minecraft.net", StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidDataException("رابط سكن Minecraft غير صالح.");
        }

        var secureUri = new UriBuilder(uri) { Scheme = Uri.UriSchemeHttps, Port = -1 }.Uri;
        using var response = await Http.GetAsync(
            secureUri, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
        response.EnsureSuccessStatusCode();

        if (response.Content.Headers.ContentLength is long length && length > 8 * 1024 * 1024)
            throw new InvalidDataException("حجم صورة السكن أكبر من الحد المسموح.");

        var bytes = await response.Content.ReadAsByteArrayAsync(cancellationToken);
        if (bytes.Length > 8 * 1024 * 1024)
            throw new InvalidDataException("حجم صورة السكن أكبر من الحد المسموح.");

        BitmapImage bitmap;
        using (var stream = new MemoryStream(bytes))
        {
            bitmap = new BitmapImage();
            bitmap.BeginInit();
            bitmap.CacheOption = BitmapCacheOption.OnLoad;
            bitmap.StreamSource = stream;
            bitmap.EndInit();
            bitmap.Freeze();
        }

        if (bitmap.PixelWidth < 64 || bitmap.PixelHeight < 32)
            throw new InvalidDataException("أبعاد صورة السكن غير مدعومة.");

        await Dispatcher.InvokeAsync(() => BuildCharacter(bitmap, slimModel));
    }

    public void ClearSkin()
    {
        _character.Children.Clear();
    }

    private void BuildCharacter(BitmapSource skin, bool slim)
    {
        _character.Children.Clear();
        var legacy = skin.PixelHeight <= 32;
        var armWidth = slim ? 0.1875 : 0.25;

        var head = BoxUv(skin, (8, 8, 8, 8), (8, 8, 8, 8), (0, 8, 8, 8),
            (16, 8, 8, 8), (24, 8, 8, 8), (16, 0, 8, 8), (8, 0, 8, 8));
        var body = BoxUv(skin, (16, 20, 4, 12), (20, 20, 8, 12), (16, 20, 4, 12),
            (28, 20, 4, 12), (32, 20, 8, 12), (28, 16, 8, 4), (20, 16, 8, 4));
        var rightArm = BoxUv(skin, (40, 20, 4, 12), (44, 20, 4, 12), (40, 20, 4, 12),
            (48, 20, 4, 12), (52, 20, 4, 12), (48, 16, 4, 4), (44, 16, 4, 4));
        var leftArm = legacy
            ? rightArm
            : BoxUv(skin, (32, 52, 4, 12), (36, 52, 4, 12), (32, 52, 4, 12),
                (40, 52, 4, 12), (44, 52, 4, 12), (40, 48, 4, 4), (36, 48, 4, 4));
        var rightLeg = BoxUv(skin, (0, 20, 4, 12), (4, 20, 4, 12), (0, 20, 4, 12),
            (8, 20, 4, 12), (12, 20, 4, 12), (8, 16, 4, 4), (4, 16, 4, 4));
        var leftLeg = legacy
            ? rightLeg
            : BoxUv(skin, (16, 52, 4, 12), (20, 52, 4, 12), (16, 52, 4, 12),
                (24, 52, 4, 12), (28, 52, 4, 12), (24, 48, 4, 4), (20, 48, 4, 4));

        AddTexturedBox(skin, -0.25, 1.5, -0.25, 0.5, 0.5, 0.5, head);
        AddTexturedBox(skin, -0.25, 0.75, -0.125, 0.5, 0.75, 0.25, body);
        AddTexturedBox(skin, -0.25, 0.0, -0.125, 0.25, 0.75, 0.25, rightLeg);
        AddTexturedBox(skin, 0.0, 0.0, -0.125, 0.25, 0.75, 0.25, leftLeg);
        AddTexturedBox(skin, -0.5, 0.75, -0.125, armWidth, 0.75, 0.25, rightArm);
        AddTexturedBox(skin, 0.5 - armWidth, 0.75, -0.125, armWidth, 0.75, 0.25, leftArm);

        if (!legacy)
        {
            var hat = BoxUv(skin, (32, 8, 8, 8), (40, 8, 8, 8), (32, 8, 8, 8),
                (48, 8, 8, 8), (56, 8, 8, 8), (48, 0, 8, 8), (40, 0, 8, 8));
            var jacket = BoxUv(skin, (16, 36, 4, 12), (20, 36, 8, 12), (16, 36, 4, 12),
                (28, 36, 4, 12), (32, 36, 8, 12), (28, 32, 8, 4), (20, 32, 8, 4));
            AddTexturedBox(skin, -0.265, 1.49, -0.265, 0.53, 0.53, 0.53, hat);
            AddTexturedBox(skin, -0.26, 0.74, -0.135, 0.52, 0.77, 0.27, jacket);
        }

        _yaw.Angle = -22;
        _pitch.Angle = 0;
        _camera.FieldOfView = 38;
    }

    private static SkinBoxUv BoxUv(
        BitmapSource skin,
        (int x, int y, int w, int h) right,
        (int x, int y, int w, int h) front,
        (int x, int y, int w, int h) left,
        (int x, int y, int w, int h) back,
        (int x, int y, int w, int h) top,
        (int x, int y, int w, int h) bottom,
        bool unused = false)
    {
        return new SkinBoxUv(
            Uv(skin, right), Uv(skin, front), Uv(skin, left),
            Uv(skin, back), Uv(skin, top), Uv(skin, bottom));
    }

    private static Rect Uv(BitmapSource skin, (int x, int y, int w, int h) region)
    {
        var atlasHeight = skin.PixelHeight <= 32 ? 32d : 64d;
        return new Rect(region.x / 64d, region.y / atlasHeight,
            region.w / 64d, region.h / atlasHeight);
    }

    private void AddTexturedBox(
        BitmapSource skin,
        double x, double y, double z,
        double width, double height, double depth,
        SkinBoxUv uv)
    {
        var x0 = x;
        var x1 = x + width;
        var y0 = y;
        var y1 = y + height;
        var z0 = z;
        var z1 = z + depth;

        var mesh = new MeshGeometry3D();
        AddFace(mesh,
            new Point3D(x0, y1, z1), new Point3D(x1, y1, z1),
            new Point3D(x1, y0, z1), new Point3D(x0, y0, z1), uv.Front);
        AddFace(mesh,
            new Point3D(x1, y1, z0), new Point3D(x0, y1, z0),
            new Point3D(x0, y0, z0), new Point3D(x1, y0, z0), uv.Back);
        AddFace(mesh,
            new Point3D(x1, y1, z1), new Point3D(x1, y1, z0),
            new Point3D(x1, y0, z0), new Point3D(x1, y0, z1), uv.Right);
        AddFace(mesh,
            new Point3D(x0, y1, z0), new Point3D(x0, y1, z1),
            new Point3D(x0, y0, z1), new Point3D(x0, y0, z0), uv.Left);
        AddFace(mesh,
            new Point3D(x0, y1, z0), new Point3D(x1, y1, z0),
            new Point3D(x1, y1, z1), new Point3D(x0, y1, z1), uv.Top);
        AddFace(mesh,
            new Point3D(x0, y0, z1), new Point3D(x1, y0, z1),
            new Point3D(x1, y0, z0), new Point3D(x0, y0, z0), uv.Bottom);

        var brush = new ImageBrush(skin) { Stretch = Stretch.Fill };
        var material = new DiffuseMaterial(brush);
        _character.Children.Add(new GeometryModel3D(mesh, material)
        {
            BackMaterial = material
        });
    }

    private static void AddFace(
        MeshGeometry3D mesh,
        Point3D topLeft, Point3D topRight,
        Point3D bottomRight, Point3D bottomLeft,
        Rect uv)
    {
        var offset = mesh.Positions.Count;
        mesh.Positions.Add(topLeft);
        mesh.Positions.Add(topRight);
        mesh.Positions.Add(bottomRight);
        mesh.Positions.Add(bottomLeft);

        mesh.TextureCoordinates.Add(new Point(uv.X, uv.Y));
        mesh.TextureCoordinates.Add(new Point(uv.X + uv.Width, uv.Y));
        mesh.TextureCoordinates.Add(new Point(uv.X + uv.Width, uv.Y + uv.Height));
        mesh.TextureCoordinates.Add(new Point(uv.X, uv.Y + uv.Height));

        mesh.TriangleIndices.Add(offset);
        mesh.TriangleIndices.Add(offset + 1);
        mesh.TriangleIndices.Add(offset + 2);
        mesh.TriangleIndices.Add(offset);
        mesh.TriangleIndices.Add(offset + 2);
        mesh.TriangleIndices.Add(offset + 3);
    }

    private sealed record SkinBoxUv(
        Rect Right, Rect Front, Rect Left,
        Rect Back, Rect Top, Rect Bottom);
}
