using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;

namespace FakutoriSaveManager
{
    internal enum ModPackageKind
    {
        FakutoriMod,        // 万物工厂（Fakutori）的 BepInEx 模组 / 补丁（plugins、patchers 或根目录 DLL）
        OtherBepInExMod,    // BepInEx 模组，但不是本游戏的模组
        PrerequisitePack,   // BepInEx 前置包 / 模组加载器整包（winhttp.dll + BepInEx/core），不是模组
        NotModPackage,      // 压缩包，但里面没有 BepInEx 模组 DLL
        NotZip,             // 不是 .zip 文件
        Error
    }

    internal sealed class ModPackageInfo
    {
        public string ZipPath;
        public string FileName;
        public long SizeBytes;
        public ModPackageKind Kind;
        public readonly List<string> DllNames = new List<string>();
        public string PluginGuid;
        public string Message;
    }

    // 检测拖入 / 选择的压缩包是否为《万物工厂（Fakutori）》的模组：
    // - 先看是不是加载器整包（含 winhttp.dll / doorstop_config.ini / BepInEx/core/BepInEx.dll）；
    // - 再读取其余的 DLL（根目录、BepInEx/plugins、BepInEx/patchers 等，跳过 BepInEx/core 加载器 DLL），
    //   若某个 DLL 含 BepInEx 插件/补丁标记，且包含本游戏标识（Fakutori / FakutoriMods / com.richard.fakutori），
    //   即判定为本游戏模组。既支持插件（BaseUnityPlugin），也支持预加载补丁（BasePatcher）。
    internal static class ModPackageInspector
    {
        private const long MaxDllBytes = 64L * 1024 * 1024;

        public static ModPackageInfo Inspect(string zipPath)
        {
            var info = new ModPackageInfo
            {
                ZipPath = zipPath,
                FileName = string.IsNullOrEmpty(zipPath) ? string.Empty : Path.GetFileName(zipPath)
            };
            if (string.IsNullOrEmpty(zipPath) || !File.Exists(zipPath))
            {
                info.Kind = ModPackageKind.Error;
                info.Message = "file not found";
                return info;
            }
            try { info.SizeBytes = new FileInfo(zipPath).Length; } catch { }
            if (!zipPath.EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
            {
                info.Kind = ModPackageKind.NotZip;
                info.Message = "not a .zip archive";
                return info;
            }

            bool hasLoader = false;
            bool hasPlugin = false;
            bool hasFakutori = false;
            bool hasPluginDll = false;
            try
            {
                using (FileStream fs = File.OpenRead(zipPath))
                using (var zip = new ZipArchive(fs, ZipArchiveMode.Read))
                {
                    foreach (ZipArchiveEntry entry in zip.Entries)
                    {
                        string full = entry.FullName.Replace('\\', '/');
                        if (full.Length == 0 || full.EndsWith("/")) continue;
                        string lower = full.ToLowerInvariant();
                        string name = Path.GetFileName(lower);
                        if (name == "winhttp.dll" || name == "doorstop_config.ini" || name == ".doorstop_version" || lower == "bepinex/core/bepinex.dll")
                        {
                            hasLoader = true;
                            continue;
                        }
                        if (lower.StartsWith("bepinex/core/")) continue; // BepInEx 自带的加载器 DLL 不算模组
                        if (!lower.EndsWith(".dll")) continue;

                        byte[] bytes = ReadEntryBytes(entry);
                        if (bytes == null || bytes.Length == 0) continue;
                        string text = Encoding.ASCII.GetString(bytes);
                        bool isBepInExContent = text.IndexOf("BepInEx", StringComparison.OrdinalIgnoreCase) >= 0
                            || text.IndexOf("BepInPlugin", StringComparison.OrdinalIgnoreCase) >= 0
                            || text.IndexOf("BasePatcher", StringComparison.OrdinalIgnoreCase) >= 0;
                        bool isFakutori = text.IndexOf("fakutori", StringComparison.OrdinalIgnoreCase) >= 0;
                        if (!isBepInExContent) continue;
                        hasPlugin = true;
                        if (!info.DllNames.Contains(Path.GetFileName(full))) info.DllNames.Add(Path.GetFileName(full));
                        if (isFakutori)
                        {
                            hasFakutori = true;
                            if (info.PluginGuid == null) info.PluginGuid = FindIdentifier(text);
                        }
                        else
                        {
                            hasPluginDll = true;
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                info.Kind = ModPackageKind.Error;
                info.Message = ex.Message;
                return info;
            }

            if (hasLoader)
            {
                info.Kind = ModPackageKind.PrerequisitePack;
                info.Message = info.DllNames.Count > 0
                    ? "BepInEx loader pack with bundled plugin: " + string.Join(", ", info.DllNames.ToArray())
                    : "BepInEx loader pack";
            }
            else if (hasPlugin && hasFakutori)
            {
                info.Kind = ModPackageKind.FakutoriMod;
                info.Message = "Fakutori mod";
            }
            else if (hasPlugin || hasPluginDll)
            {
                info.Kind = ModPackageKind.OtherBepInExMod;
                info.Message = "BepInEx plugin for another game";
            }
            else
            {
                info.Kind = ModPackageKind.NotModPackage;
                info.Message = "no BepInEx mod DLL inside";
            }
            return info;
        }

        private static byte[] ReadEntryBytes(ZipArchiveEntry entry)
        {
            try
            {
                if (entry.Length > MaxDllBytes) return null;
                using (Stream input = entry.Open())
                using (var memory = new MemoryStream())
                {
                    byte[] buffer = new byte[81920];
                    int read;
                    while ((read = input.Read(buffer, 0, buffer.Length)) > 0)
                    {
                        memory.Write(buffer, 0, read);
                        if (memory.Length > MaxDllBytes) return null;
                    }
                    return memory.ToArray();
                }
            }
            catch { return null; }
        }

        // 优先取 com.* 形式的插件 GUID；否则退回任意含 fakutori 的命名空间 / 标识。
        private static string FindIdentifier(string text)
        {
            try
            {
                Match guid = Regex.Match(text, @"com\.[A-Za-z0-9_.]*fakutori[A-Za-z0-9_.]*", RegexOptions.IgnoreCase);
                if (guid.Success) return guid.Value;
                Match token = Regex.Match(text, @"[A-Za-z0-9_.]*fakutori[A-Za-z0-9_.]*", RegexOptions.IgnoreCase);
                if (token.Success && token.Value.IndexOf('.') >= 0) return token.Value;
            }
            catch { }
            return null;
        }
    }
}