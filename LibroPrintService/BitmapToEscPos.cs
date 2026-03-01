using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

namespace LibroPrinterService;

/// <summary>
/// Bitmap 이미지를 ESC/POS 래스터 데이터로 변환한다.
///
/// 변환 흐름:
/// Bitmap → 576px 폭 리사이즈 → 그레이스케일 → 1bit 흑백 → ESC/POS 래스터 바이트
/// </summary>
public class BitmapToEscPos
{
    private readonly PrinterConfig _config;

    public BitmapToEscPos(PrinterConfig config)
    {
        _config = config;
    }

    /// <summary>
    /// Bitmap을 ESC/POS 래스터 이미지 데이터(헤더 포함)로 변환한다.
    /// </summary>
    public byte[] Convert(Bitmap source)
    {
        // 1. 576 dots 폭으로 리사이즈
        var resized = ResizeToWidth(source, _config.Paper.PrintableWidthDots);

        // 2. 하단 빈 영역 제거
        if (_config.TrimBottomWhitespace)
        {
            resized = TrimBottomWhitespace(resized, _config.BottomMarginDots);
        }

        // 3. 그레이스케일 변환
        var grayscale = ToGrayscale(resized);

        // 4. 1bit 흑백 변환 (디더링)
        bool[,] binaryImage = _config.DitherMethod?.ToLower() == "floydsteinberg"
            ? FloydSteinbergDither(grayscale, _config.Threshold)
            : ThresholdDither(grayscale, _config.Threshold);

        // 5. ESC/POS 래스터 바이트 생성
        int width = binaryImage.GetLength(1);
        int height = binaryImage.GetLength(0);
        int bytesPerLine = _config.Paper.RasterLineBytes; // 72

        using var ms = new MemoryStream();

        // 래스터 이미지 헤더
        var header = EscPosCommands.RasterImageHeader(0, bytesPerLine, height);
        ms.Write(header, 0, header.Length);

        // 래스터 데이터 (각 행을 바이트로 패킹)
        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x += 8)
            {
                byte b = 0;
                for (int bit = 0; bit < 8; bit++)
                {
                    int px = x + bit;
                    if (px < width && binaryImage[y, px])
                    {
                        b |= (byte)(0x80 >> bit);
                    }
                }
                ms.WriteByte(b);
            }
        }

        // 리소스 해제
        if (resized != source) resized.Dispose();
        grayscale.Dispose();

        return ms.ToArray();
    }

    /// <summary>
    /// EMF(Enhanced Metafile) 스풀 데이터를 Bitmap으로 변환한다.
    /// Windows Print Spooler가 생성하는 EMF 파일 처리용.
    /// </summary>
    public Bitmap EmfToBitmap(string emfPath)
    {
        using var metafile = new Metafile(emfPath);
        int targetWidth = _config.Paper.PrintableWidthDots; // 576
        float scale = (float)targetWidth / metafile.Width;
        int targetHeight = (int)(metafile.Height * scale);

        var bitmap = new Bitmap(targetWidth, targetHeight, PixelFormat.Format32bppArgb);
        bitmap.SetResolution(_config.Paper.Dpi, _config.Paper.Dpi);

        using (var g = Graphics.FromImage(bitmap))
        {
            g.Clear(Color.White);
            g.SmoothingMode = SmoothingMode.HighQuality;
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.DrawImage(metafile, 0, 0, targetWidth, targetHeight);
        }

        return bitmap;
    }

    /// <summary>
    /// Bitmap을 지정 폭으로 리사이즈한다 (비율 유지).
    /// </summary>
    public static Bitmap ResizeToWidth(Bitmap src, int targetWidth)
    {
        if (src.Width == targetWidth) return src;

        float ratio = (float)targetWidth / src.Width;
        int targetHeight = (int)(src.Height * ratio);

        var resized = new Bitmap(targetWidth, targetHeight, PixelFormat.Format32bppArgb);
        using (var g = Graphics.FromImage(resized))
        {
            g.Clear(Color.White);
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.DrawImage(src, 0, 0, targetWidth, targetHeight);
        }

        return resized;
    }

    /// <summary>
    /// 컬러 Bitmap을 그레이스케일로 변환한다.
    /// </summary>
    public static Bitmap ToGrayscale(Bitmap src)
    {
        var gray = new Bitmap(src.Width, src.Height, PixelFormat.Format32bppArgb);
        using (var g = Graphics.FromImage(gray))
        {
            var colorMatrix = new ColorMatrix(new float[][]
            {
                new float[] { 0.299f, 0.299f, 0.299f, 0, 0 },
                new float[] { 0.587f, 0.587f, 0.587f, 0, 0 },
                new float[] { 0.114f, 0.114f, 0.114f, 0, 0 },
                new float[] { 0,      0,      0,      1, 0 },
                new float[] { 0,      0,      0,      0, 1 }
            });

            using var attrs = new ImageAttributes();
            attrs.SetColorMatrix(colorMatrix);
            g.DrawImage(src,
                new Rectangle(0, 0, src.Width, src.Height),
                0, 0, src.Width, src.Height,
                GraphicsUnit.Pixel, attrs);
        }

        return gray;
    }

    /// <summary>
    /// 단순 임계값 이진화. gray < threshold → black(true)
    /// </summary>
    public static bool[,] ThresholdDither(Bitmap grayscale, int threshold)
    {
        int w = grayscale.Width;
        int h = grayscale.Height;
        var result = new bool[h, w];

        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                var pixel = grayscale.GetPixel(x, y);
                int gray = (pixel.R + pixel.G + pixel.B) / 3;
                result[y, x] = gray < threshold;
            }
        }

        return result;
    }

    /// <summary>
    /// Floyd-Steinberg 디더링으로 고품질 흑백 변환.
    /// 사진/이미지 인쇄 시 더 나은 결과.
    /// </summary>
    public static bool[,] FloydSteinbergDither(Bitmap grayscale, int threshold)
    {
        int w = grayscale.Width;
        int h = grayscale.Height;
        var errors = new float[h, w];
        var result = new bool[h, w];

        // 초기 밝기 값 로드
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                var pixel = grayscale.GetPixel(x, y);
                errors[y, x] = (pixel.R + pixel.G + pixel.B) / 3.0f;
            }

        // Floyd-Steinberg 디더링
        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                float oldPixel = errors[y, x];
                bool isBlack = oldPixel < threshold;
                result[y, x] = isBlack;

                float newPixel = isBlack ? 0f : 255f;
                float error = oldPixel - newPixel;

                // 오차 확산 (7/16, 3/16, 5/16, 1/16)
                if (x + 1 < w) errors[y, x + 1] += error * 7f / 16f;
                if (y + 1 < h)
                {
                    if (x - 1 >= 0) errors[y + 1, x - 1] += error * 3f / 16f;
                    errors[y + 1, x] += error * 5f / 16f;
                    if (x + 1 < w) errors[y + 1, x + 1] += error * 1f / 16f;
                }
            }
        }

        return result;
    }

    /// <summary>
    /// 하단의 빈 영역(흰색)을 제거한다. 연속용지 최적화용.
    /// </summary>
    public static Bitmap TrimBottomWhitespace(Bitmap bitmap, int marginDots)
    {
        int w = bitmap.Width;
        int h = bitmap.Height;
        int lastContentRow = 0;

        // 아래에서 위로 스캔
        for (int y = h - 1; y >= 0; y--)
        {
            for (int x = 0; x < w; x++)
            {
                var pixel = bitmap.GetPixel(x, y);
                int brightness = (pixel.R + pixel.G + pixel.B) / 3;
                if (brightness < 250) // 내용 있는 픽셀 발견
                {
                    lastContentRow = y;
                    goto Found;
                }
            }
        }

    Found:
        int newHeight = Math.Min(lastContentRow + marginDots, h);
        if (newHeight <= 0) newHeight = 1;

        var trimmed = new Bitmap(w, newHeight, PixelFormat.Format32bppArgb);
        using (var g = Graphics.FromImage(trimmed))
        {
            g.DrawImage(bitmap, new Rectangle(0, 0, w, newHeight),
                        new Rectangle(0, 0, w, newHeight), GraphicsUnit.Pixel);
        }

        return trimmed;
    }
}
