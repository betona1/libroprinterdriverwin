using System.Drawing;
using System.Drawing.Imaging;

namespace LibroPrinterService;

/// <summary>
/// Windows Print Spooler의 .SPL 파일에서 EMF 데이터를 추출한다.
///
/// SPL 파일 형식:
/// - EMF 스풀 타입의 SPL 파일은 EMRI(EMF Record Input) 레코드로 구성
/// - 각 레코드: [Type:DWORD][Size:DWORD][Data...]
/// - EMRI_METAFILE_DATA (0x01) 레코드에 실제 EMF 데이터 포함
/// </summary>
public static class SpoolFileReader
{
    private const uint EMRI_METAFILE_DATA = 0x00000001;
    private const uint EMRI_METAFILE_EXT = 0x0000000C;

    /// <summary>
    /// SPL 파일에서 페이지별 EMF 데이터를 추출하여 Bitmap 목록으로 반환한다.
    /// </summary>
    public static List<Bitmap> ReadSpoolFile(string splPath, int targetWidth = 576, int dpi = 203)
    {
        var bitmaps = new List<Bitmap>();
        byte[] data;

        // 스풀러가 파일을 잠글 수 있으므로 복사해서 읽기
        string tempPath = Path.GetTempFileName();
        try
        {
            File.Copy(splPath, tempPath, overwrite: true);
            data = File.ReadAllBytes(tempPath);
        }
        finally
        {
            try { File.Delete(tempPath); } catch { }
        }

        // 방법 1: SPL 파일을 직접 EMF로 열어보기
        try
        {
            var bitmap = LoadAsMetafile(data, targetWidth, dpi);
            if (bitmap != null)
            {
                bitmaps.Add(bitmap);
                return bitmaps;
            }
        }
        catch { }

        // 방법 2: EMRI 레코드 파싱하여 EMF 추출
        var emfChunks = ExtractEmfFromEmriRecords(data);
        foreach (var chunk in emfChunks)
        {
            try
            {
                var bitmap = LoadAsMetafile(chunk, targetWidth, dpi);
                if (bitmap != null)
                    bitmaps.Add(bitmap);
            }
            catch { }
        }

        // 방법 3: EMF 시그니처 스캔
        if (bitmaps.Count == 0)
        {
            var emfBySignature = ScanForEmfSignature(data);
            foreach (var chunk in emfBySignature)
            {
                try
                {
                    var bitmap = LoadAsMetafile(chunk, targetWidth, dpi);
                    if (bitmap != null)
                        bitmaps.Add(bitmap);
                }
                catch { }
            }
        }

        return bitmaps;
    }

    /// <summary>
    /// 바이트 배열을 EMF(Metafile)로 열어 Bitmap으로 변환한다.
    /// </summary>
    private static Bitmap? LoadAsMetafile(byte[] data, int targetWidth, int dpi)
    {
        using var ms = new MemoryStream(data);
        using var metafile = new Metafile(ms);

        if (metafile.Width <= 0 || metafile.Height <= 0)
            return null;

        float scale = (float)targetWidth / metafile.Width;
        int targetHeight = (int)(metafile.Height * scale);
        if (targetHeight <= 0) targetHeight = 1;

        var bitmap = new Bitmap(targetWidth, targetHeight, PixelFormat.Format32bppArgb);
        bitmap.SetResolution(dpi, dpi);

        using (var g = Graphics.FromImage(bitmap))
        {
            g.Clear(Color.White);
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.HighQuality;
            g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
            g.DrawImage(metafile, 0, 0, targetWidth, targetHeight);
        }

        return bitmap;
    }

    /// <summary>
    /// EMRI 레코드 형식을 파싱하여 EMF 데이터 청크를 추출한다.
    /// </summary>
    private static List<byte[]> ExtractEmfFromEmriRecords(byte[] data)
    {
        var results = new List<byte[]>();
        int offset = 0;

        while (offset + 8 <= data.Length)
        {
            uint recordType = BitConverter.ToUInt32(data, offset);
            uint recordSize = BitConverter.ToUInt32(data, offset + 4);

            if (recordSize == 0 || offset + 8 + recordSize > data.Length)
                break;

            if (recordType == EMRI_METAFILE_DATA || recordType == EMRI_METAFILE_EXT)
            {
                byte[] emfData = new byte[recordSize];
                Array.Copy(data, offset + 8, emfData, 0, (int)recordSize);
                results.Add(emfData);
            }

            offset += 8 + (int)recordSize;
            // DWORD 정렬
            offset = (offset + 3) & ~3;
        }

        return results;
    }

    /// <summary>
    /// 바이트 배열에서 EMF 파일 시그니처를 찾아 추출한다.
    /// EMF 헤더: 오프셋 40에 " EMF" (0x20 0x45 0x4D 0x46)
    /// </summary>
    private static List<byte[]> ScanForEmfSignature(byte[] data)
    {
        var results = new List<byte[]>();
        byte[] signature = { 0x20, 0x45, 0x4D, 0x46 }; // " EMF"

        for (int i = 0; i <= data.Length - 44; i++)
        {
            if (i + 40 + 4 > data.Length) break;

            // EMF 시그니처 확인 (오프셋 40)
            bool match = true;
            for (int j = 0; j < 4; j++)
            {
                if (data[i + 40 + j] != signature[j])
                {
                    match = false;
                    break;
                }
            }

            if (!match) continue;

            // EMR_HEADER의 첫 번째 DWORD가 1이어야 함 (EMR_HEADER type)
            uint recordType = BitConverter.ToUInt32(data, i);
            if (recordType != 1) continue;

            // EMF 파일 크기 (오프셋 48, DWORD)
            if (i + 52 > data.Length) continue;
            uint emfSize = BitConverter.ToUInt32(data, i + 48);

            if (emfSize > 0 && i + emfSize <= data.Length && emfSize < 100_000_000)
            {
                byte[] emfData = new byte[emfSize];
                Array.Copy(data, i, emfData, 0, (int)emfSize);
                results.Add(emfData);
                i += (int)emfSize - 1; // 다음 EMF로 건너뛰기
            }
        }

        return results;
    }
}
