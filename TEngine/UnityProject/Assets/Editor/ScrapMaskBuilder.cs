using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;

// 直接取源 PNG，避免受图集压缩、旋转或平台缩放影响。
public sealed class ScrapMaskBuilder : AssetPostprocessor, IPreprocessBuildWithReport
{
    const string Root = "Assets/AssetRaw/UIRaw/Atlas/";
    const string Output = "Assets/AssetRaw/Actor/GameView/ScrapMasks.bytes";
    static readonly string[] Groups = { "GameElement", "CommonIcon" };
    public int callbackOrder => 0;

    public void OnPreprocessBuild(BuildReport report)
    {
        if (Build()) throw new BuildFailedException("物件遮罩已更新，请重新构建资源包后再打包。");
    }

    static bool InputPath(string path) =>
        path.EndsWith(".png", StringComparison.OrdinalIgnoreCase) &&
        !path.EndsWith("-shadow.png", StringComparison.OrdinalIgnoreCase) &&
        Groups.Any(group => path.StartsWith(Root + group + "/", StringComparison.Ordinal));

    static void OnPostprocessAllAssets(string[] imported, string[] deleted, string[] moved, string[] from)
    {
        if (!imported.Concat(deleted).Concat(moved).Concat(from).Any(InputPath)) return;
        EditorApplication.delayCall -= Generate;
        EditorApplication.delayCall += Generate;
    }

    [MenuItem("Tools/回收站工具/生成并检查物件遮罩")]
    public static void Generate() => Build();

    static bool Build()
    {
        var files = Groups.SelectMany(g => Directory.GetFiles(Root + g, "*.png"))
            .Select(p => p.Replace('\\','/')).Where(InputPath).OrderBy(p => p, StringComparer.Ordinal).ToArray();
        if (files.Length == 0 || files.Select(p => Path.GetFileNameWithoutExtension(p)).Distinct().Count() != files.Length)
            throw new InvalidDataException("物件遮罩源图为空或有重名");
        using var data = new MemoryStream();
        using var writer = new BinaryWriter(data);
        writer.Write(0x314D4353); // SCM1
        writer.Write(files.Length);
        foreach (var path in files)
        {
            var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            try
            {
                if (!texture.LoadImage(File.ReadAllBytes(path))) throw new InvalidDataException(path);
                Encode(writer, Path.GetFileNameWithoutExtension(path), texture);
            }
            finally { UnityEngine.Object.DestroyImmediate(texture); }
        }
        writer.Flush();
        var bytes = data.ToArray();
        if (File.Exists(Output) && File.ReadAllBytes(Output).SequenceEqual(bytes)) return false;
        File.WriteAllBytes(Output, bytes);
        AssetDatabase.ImportAsset(Output);
        Debug.Log($"ScrapMasks: {files.Length} sprites, {bytes.Length} bytes");
        return true;
    }

    static void Encode(BinaryWriter writer, string name, Texture2D texture)
    {
        int w = texture.width, h = texture.height;
        var pixels = texture.GetPixels32();
        bool Solid(int x, int y) => pixels[y * w + x].a >= 128;
        int Center(int i, int from, int to) => (2 * i + 1) * to / (2 * from);
        // 从透明外边缘做四邻域遍历，仅检查美术规范，不改写原图。
        var exterior = new bool[w * h];
        var queue = new Queue<int>();
        void Visit(int x, int y)
        {
            if ((uint)x >= w || (uint)y >= h || Solid(x, y)) return;
            int i = y * w + x;
            if (exterior[i]) return;
            exterior[i] = true;
            queue.Enqueue(i);
        }
        for (int x = 0; x < w; x++) { Visit(x, 0); Visit(x, h - 1); }
        for (int y = 0; y < h; y++) { Visit(0, y); Visit(w - 1, y); }
        while (queue.Count > 0)
        {
            int i = queue.Dequeue(), x = i % w, y = i / w;
            Visit(x-1,y); Visit(x+1,y); Visit(x,y-1); Visit(x,y+1);
        }
        for (int i = 0; i < pixels.Length; i++)
            if (!exterior[i] && pixels[i].a < 128)
            {
                Debug.LogWarning(name + " 存在内部镂空，请检查物件原图");
                break;
            }
        int size = 64;
        byte[] bits;
        float score;
        bool Hit(int x, int y, byte[] map) =>
            (uint)x < size && (uint)y < size && (map[(y * size + x) >> 3] & (1 << (x & 7))) != 0;

        while (true)
        {
            bits = new byte[size * size / 8];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
                if (Solid(Center(x, size, w), Center(y, size, h)))
                    bits[(y * size + x) >> 3] |= (byte)(1 << (x & 7));

            int intersection = 0, union = 0;
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                bool actual = Solid(x, y);
                bool hit = Hit(Center(x, w, size), Center(y, h, size), bits);
                if (actual || hit) union++;
                if (actual && hit) intersection++;
            }
            if (intersection == 0) throw new InvalidDataException(name + " 缺少有效轮廓");
            score = (float)intersection / union;
            if (score >= .97f || size == 128) break;
            size = 128;
        }

        // 普通支撑沿用 8×8 采样，容器边缘相交用细轮廓复查。
        ulong samples = 0;
        for (int i = 0; i < 64; i++)
            if (Solid(Center(i % 8, 8, w), Center(i / 8, 8, h))) samples |= 1UL << i;
        if (samples == 0) throw new InvalidDataException(name + " 缺少支撑采样点");
        var edge = new List<byte>();
        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
        {
            if (!Hit(x,y,bits) || (Hit(x-1,y,bits) && Hit(x+1,y,bits) &&
                Hit(x,y-1,bits) && Hit(x,y+1,bits))) continue;
            edge.Add((byte)x);
            edge.Add((byte)y);
        }
        writer.Write(name);
        writer.Write((byte)size);
        writer.Write(samples);
        writer.Write(bits);
        writer.Write(checked((ushort)edge.Count));
        writer.Write(edge.ToArray());
        string info = $"ScrapMask {name} {size} IoU={score:P2}";
        if (score < .97f) Debug.LogWarning(info);
        else Debug.Log(info);
    }
}
