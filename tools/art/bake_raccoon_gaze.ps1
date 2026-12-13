$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing
$drawing = [System.Drawing.Bitmap].Assembly.Location
Add-Type -ReferencedAssemblies $drawing -TypeDefinition @'
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

public static class GazeAtlas
{
    private const int Scale = 3;
    private const int Left = 238, Top = 186, Width = 196, Height = 60;
    private const int Columns = 8, Rows = 12;

    public static void Render(string output)
    {
        float[] targetsX = {0, -15, -15, 7, 7, -2, -2, 0};
        float[] targetsY = {0, 0, 0, 1, 1, -9, -9, 0};
        float[] zooms = {0, .70f, 1, .73f, .97f, .65f, .80f, 0};
        int[] keys = {0, 14, 21, 40, 47, 62, 69, 88};
        using (var atlas = new Bitmap(Columns * Width, Rows * Height, PixelFormat.Format32bppArgb))
        using (var pack = Graphics.FromImage(atlas))
        using (var fixedFace = new Bitmap(Width * Scale, Height * Scale))
        using (var canvas = new Bitmap(Width * Scale, Height * Scale))
        using (var matte = new Bitmap(Width, Height, PixelFormat.Format32bppArgb))
        using (var tile = new Bitmap(Width, Height, PixelFormat.Format32bppArgb))
        {
            using (var paint = Graphics.FromImage(fixedFace))
            {
                Prepare(paint);
                using (var eye = NaturalEye())
                using (var sclera = new LinearGradientBrush(new Rectangle(241, 191, 79, 52),
                    Color.FromArgb(198, 192, 197), Color.FromArgb(250, 246, 244), 90f))
                    paint.FillPath(sclera, eye);
                using (var lens = Lens())
                using (var recess = new PathGradientBrush(lens))
                {
                    recess.CenterColor = Color.FromArgb(12, 67, 76);
                    recess.SurroundColors = new[] { Color.FromArgb(7, 20, 25) };
                    paint.FillPath(recess, lens);
                }
                using (var lens = Lens())
                {
                    paint.SetClip(lens);
                    for (int i = 0; i < 8; ++i)
                    {
                        double angle = i * Math.PI / 4 + .37;
                        float x = 405.5f + 21f * (float)Math.Cos(angle);
                        float y = 217f + 22f * (float)Math.Sin(angle);
                        using (var strut = new Pen(Color.FromArgb(63, 42, 160, 177), 1.7f))
                            paint.DrawLine(strut, 405.5f, 217, x, y);
                    }
                }
            }
            pack.CompositingMode = CompositingMode.SourceCopy;
            Downsample(fixedFace, matte);
            int segment = 0;
            for (int frame = 0; frame <= keys[keys.Length - 1]; ++frame)
            {
                if (segment < keys.Length - 2 && frame >= keys[segment + 1]) ++segment;
                float t = (frame - keys[segment]) / (float)(keys[segment + 1] - keys[segment]);
                t = t * t * (3 - 2 * t);
                float dx = Mix(targetsX, segment, t);
                float dy = Mix(targetsY, segment, t);
                using (var paint = Graphics.FromImage(canvas))
                {
                    paint.Clear(Color.Transparent);
                    paint.DrawImageUnscaled(fixedFace, 0, 0);
                    Prepare(paint);
                    Pupil(paint, 291f + dx, 215f + dy);
                    Optic(paint, 405.5f + dx * .36f, 217f + dy * .34f, Mix(zooms, segment, t));
                }
                Downsample(canvas, tile);
                // Keep the antialiased edge fixed even when the pupil touches the painted outline.
                for (int y = 0; y < Height; ++y)
                for (int x = 0; x < Width; ++x)
                {
                    int alpha = matte.GetPixel(x, y).A;
                    Color pixel = tile.GetPixel(x, y);
                    if (pixel.A != alpha) tile.SetPixel(x, y, Color.FromArgb(alpha, pixel));
                }
                pack.DrawImageUnscaled(tile, frame % Columns * Width, frame / Columns * Height);
            }
            atlas.Save(output, ImageFormat.Png);
        }
    }

    private static void Downsample(Bitmap source, Bitmap target)
    {
        using (var paint = Graphics.FromImage(target))
        {
            paint.CompositingMode = CompositingMode.SourceCopy;
            paint.InterpolationMode = InterpolationMode.HighQualityBicubic;
            paint.DrawImage(source, new Rectangle(0, 0, Width, Height),
                new Rectangle(0, 0, source.Width, source.Height), GraphicsUnit.Pixel);
        }
    }

    private static float Mix(float[] values, int i, float t)
    {
        return values[i] + (values[i + 1] - values[i]) * t;
    }

    private static void Prepare(Graphics paint)
    {
        paint.SmoothingMode = SmoothingMode.AntiAlias;
        paint.InterpolationMode = InterpolationMode.HighQualityBicubic;
        paint.ScaleTransform(Scale, Scale);
        paint.TranslateTransform(-Left, -Top);
    }

    private static GraphicsPath NaturalEye()
    {
        var eye = new GraphicsPath();
        eye.AddBezier(244, 194.5f, 267, 195, 293, 207, 316, 213);
        eye.AddBezier(316, 213, 313, 226, 300, 242, 277, 240);
        eye.AddBezier(277, 240, 255, 238, 240, 222, 244, 194.5f);
        eye.CloseFigure();
        return eye;
    }

    private static GraphicsPath Lens()
    {
        var lens = new GraphicsPath();
        lens.AddEllipse(381, 191, 49, 51);
        return lens;
    }

    private static void Pupil(Graphics paint, float x, float y)
    {
        using (var clip = NaturalEye()) paint.SetClip(clip);
        using (var iris = new GraphicsPath())
        {
            iris.AddEllipse(x - 18.5f, y - 18.3f, 37f, 36.6f);
            using (var gradient = new PathGradientBrush(iris))
            {
                gradient.CenterColor = Color.FromArgb(69, 63, 63);
                gradient.SurroundColors = new[] { Color.FromArgb(20, 18, 19) };
                paint.FillPath(gradient, iris);
            }
        }
        using (var black = new SolidBrush(Color.FromArgb(15, 14, 16)))
            paint.FillEllipse(black, x - 12.7f, y - 13.4f, 25.4f, 26.8f);
        using (var shine = new SolidBrush(Color.FromArgb(248, 245, 245)))
            paint.FillEllipse(shine, x - 14, y - 7.8f, 9, 5.5f);
        paint.ResetClip();
    }

    private static void Optic(Graphics paint, float x, float y, float zoom)
    {
        using (var clip = Lens()) paint.SetClip(clip);
        Glow(paint, x, y, 23f - 4f * zoom, Color.FromArgb(238, 16, 194, 219), Color.FromArgb(0, 10, 80, 89));
        using (var ring = new Pen(Color.FromArgb(209, 22, 192, 214), 1.5f))
        {
            float r = 15f - 3.5f * zoom;
            paint.DrawEllipse(ring,x-r,y-r,2*r,2*r);
        }
        Glow(paint, x, y, 13.9f - 3.8f * zoom, Color.FromArgb(255, 198, 254, 255), Color.FromArgb(180, 10, 161, 190));
        paint.ResetClip();
    }

    private static void Glow(Graphics paint, float x, float y, float radius, Color centre, Color edge)
    {
        using (var path = new GraphicsPath())
        {
            path.AddEllipse(x-radius,y-radius,radius*2,radius*2);
            using (var diffuse = new PathGradientBrush(path))
            {
                diffuse.CenterColor = centre;
                diffuse.SurroundColors = new[] { edge };
                paint.FillPath(diffuse, path);
            }
        }
    }
}
'@
$output = Join-Path (Get-Location) 'Assets/_Game/Content/Resources/Visuals/Species/raccoon/gaze.png'
[GazeAtlas]::Render($output)
