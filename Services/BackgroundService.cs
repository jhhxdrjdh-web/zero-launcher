using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;

namespace AetherStrap.Services;

public static class BackgroundService
{
    public static string CustomBgDir => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "LumiLauncher", "Backgrounds");

    public static string PresetBgDir => Path.Combine(AppContext.BaseDirectory, "Assets", "Backgrounds");

    private static readonly (string id, float phase, float[][] colors)[] Presets =
    {
        ("silk_wave", 0.4f, new[] { new[] { 192f, 132f, 252f }, new[] { 244f, 114f, 182f }, new[] { 56f, 189f, 248f }, new[] { 45f, 212f, 191f }, new[] { 253f, 186f, 116f } }),
        ("aurora_flow", 1.7f, new[] { new[] { 16f, 185f, 129f }, new[] { 20f, 184f, 166f }, new[] { 79f, 70f, 229f }, new[] { 124f, 58f, 237f }, new[] { 15f, 23f, 42f } }),
        ("sunset_mesh", 2.5f, new[] { new[] { 168f, 85f, 247f }, new[] { 249f, 115f, 22f }, new[] { 251f, 113f, 133f }, new[] { 250f, 204f, 21f }, new[] { 190f, 24f, 93f } }),
        ("cosmo_neon", 3.2f, new[] { new[] { 15f, 23f, 66f }, new[] { 30f, 58f, 138f }, new[] { 217f, 70f, 239f }, new[] { 124f, 58f, 237f }, new[] { 56f, 189f, 248f } }),
        ("glass_abstract", 0.9f, new[] { new[] { 186f, 230f, 253f }, new[] { 221f, 214f, 254f }, new[] { 252f, 231f, 243f }, new[] { 204f, 251f, 241f }, new[] { 241f, 245f, 249f } })
    };

    public static void EnsurePresetsExist()
    {
        try
        {
            Directory.CreateDirectory(CustomBgDir);
            Directory.CreateDirectory(PresetBgDir);
            foreach (var (id, phase, colors) in Presets)
            {
                var path = Path.Combine(PresetBgDir, id + ".jpg");
                if (!File.Exists(path)) GenerateMeshJpg(path, 1280, 720, colors, phase);
            }
        }
        catch { }
    }

    public static string SaveCustomBackground(string sourcePath)
    {
        Directory.CreateDirectory(CustomBgDir);
        DeleteCustomBackgrounds();
        var ext = Path.GetExtension(sourcePath).ToLowerInvariant();
        if (ext is not (".png" or ".jpg" or ".jpeg" or ".webp")) ext = ".png";
        var dest = Path.Combine(CustomBgDir, $"custom_bg_{DateTimeOffset.UtcNow.ToUnixTimeSeconds()}{ext}");
        File.Copy(sourcePath, dest, true);
        return dest;
    }

    public static void DeleteCustomBackgrounds()
    {
        try
        {
            if (!Directory.Exists(CustomBgDir)) return;
            foreach (var f in Directory.EnumerateFiles(CustomBgDir, "custom_bg_*"))
                try { File.Delete(f); } catch { }
        }
        catch { }
    }

    private static void GenerateMeshJpg(string path, int w, int h, float[][] c, float phase)
    {
        using var bmp = new Bitmap(w, h, PixelFormat.Format24bppRgb);
        var bd = bmp.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.WriteOnly, PixelFormat.Format24bppRgb);
        int stride = bd.Stride;
        var buf = new byte[stride * h];
        for (int y = 0; y < h; y++)
        {
            float ny = (float)y / h;
            int row = y * stride;
            for (int x = 0; x < w; x++)
            {
                float nx = (float)x / w;
                float wave1 = MathF.Sin((nx * 3.2f + ny * 1.8f) + phase + MathF.Sin(ny * 3.1f - nx * 1.4f) * 0.85f) * 0.5f + 0.5f;
                float wave2 = MathF.Cos((nx * 2.1f - ny * 2.9f) + phase * 0.7f + MathF.Cos(nx * 2.7f + ny * 1.5f) * 0.75f) * 0.5f + 0.5f;
                float ribbon = MathF.Sin((nx * 1.9f + ny * 2.4f + wave1 * 1.35f) * 2.1f) * 0.5f + 0.5f;
                float w0 = (1f - nx) * (1f - ny) * 0.65f + wave1 * 0.55f;
                float w1 = nx * (1f - ny) * 0.65f + wave2 * 0.55f;
                float w2 = (1f - nx) * ny * 0.65f + ribbon * 0.55f;
                float w3 = nx * ny * 0.65f + (1f - wave1) * 0.45f;
                float w4 = MathF.Pow(ribbon * wave2, 1.3f) * 0.85f;
                float sum = w0 + w1 + w2 + w3 + w4;
                float r = (c[0][0] * w0 + c[1][0] * w1 + c[2][0] * w2 + c[3][0] * w3 + c[4][0] * w4) / sum;
                float g = (c[0][1] * w0 + c[1][1] * w1 + c[2][1] * w2 + c[3][1] * w3 + c[4][1] * w4) / sum;
                float b = (c[0][2] * w0 + c[1][2] * w1 + c[2][2] * w2 + c[3][2] * w3 + c[4][2] * w4) / sum;
                float sheen = MathF.Pow(MathF.Max(0f, MathF.Sin((nx * 2.8f - ny * 2.2f + wave2 * 1.2f) * 1.9f)), 3f) * 26f;
                int idx = row + x * 3;
                buf[idx] = (byte)Math.Clamp((int)(b + sheen), 0, 255);
                buf[idx + 1] = (byte)Math.Clamp((int)(g + sheen), 0, 255);
                buf[idx + 2] = (byte)Math.Clamp((int)(r + sheen), 0, 255);
            }
        }
        Marshal.Copy(buf, 0, bd.Scan0, buf.Length);
        bmp.UnlockBits(bd);
        var enc = Array.Find(ImageCodecInfo.GetImageEncoders(), e => e.MimeType == "image/jpeg");
        if (enc != null)
        {
            using var ep = new EncoderParameters(1);
            ep.Param[0] = new EncoderParameter(Encoder.Quality, 92L);
            bmp.Save(path, enc, ep);
        }
        else bmp.Save(path, ImageFormat.Jpeg);
    }
}
