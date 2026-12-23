using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace FakutoriSaveManager
{
    // 定位《万物工厂（Fakutori）》游戏目录：优先使用用户手动选择的目录，
    // 否则从 Steam 注册表 / libraryfolders.vdf / appmanifest 探测（Steam AppID 1459800）。
    internal static class GameLocator
    {
        public const string GameFolderName = "Castelet";
        public const string GameExeName = "Fakutori.exe";
        private const string SteamAppId = "1459800";

        public static bool IsValidGameDir(string dir)
        {
            if (string.IsNullOrWhiteSpace(dir)) return false;
            try { return File.Exists(Path.Combine(dir.Trim(), GameExeName)); }
            catch { return false; }
        }

        public static string Detect()
        {
            var candidates = new List<string>();
            var visited = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(@"Software\Valve\Steam"))
                {
                    string steamPath = key == null ? null : key.GetValue("SteamPath") as string;
                    if (!string.IsNullOrEmpty(steamPath)) AddSteamRoot(candidates, visited, steamPath.Replace('/', '\\'));
                }
            }
            catch { }
            try
            {
                using (RegistryKey key = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\WOW6432Node\Valve\Steam"))
                {
                    string steamPath = key == null ? null : key.GetValue("InstallPath") as string;
                    if (!string.IsNullOrEmpty(steamPath)) AddSteamRoot(candidates, visited, steamPath.Replace('/', '\\'));
                }
            }
            catch { }
            candidates.Add(@"C:\Program Files (x86)\Steam\steamapps\common\" + GameFolderName);
            candidates.Add(@"C:\Program Files\Steam\steamapps\common\" + GameFolderName);
            foreach (string candidate in candidates)
            {
                if (!IsValidGameDir(candidate)) continue;
                try { return Path.GetFullPath(candidate); } catch { return candidate; }
            }
            return null;
        }

        // 一个 Steam 根目录：读取 appmanifest_<AppID>.acf 的 installdir，并解析 libraryfolders.vdf 里的其它库。
        // visited 记录已扫描过的 Steam 根目录，避免 vdf 里指向自身的 "path" 造成无限递归。
        private static void AddSteamRoot(List<string> candidates, HashSet<string> visited, string steamRoot)
        {
            if (string.IsNullOrWhiteSpace(steamRoot)) return;
            string key;
            try { key = Path.GetFullPath(steamRoot.TrimEnd('\\', '/')).ToLowerInvariant(); } catch { key = steamRoot.ToLowerInvariant(); }
            if (!visited.Add(key)) return;
            string steamApps = Path.Combine(steamRoot, "steamapps");
            AddFromSteamApps(candidates, steamRoot, steamApps);
            AddFromSteamApps(candidates, steamRoot, Path.Combine(steamRoot, "SteamApps"));
            try
            {
                string vdf = Path.Combine(steamApps, "libraryfolders.vdf");
                if (!File.Exists(vdf)) return;
                string text = File.ReadAllText(vdf);
                foreach (Match match in Regex.Matches(text, "\"path\"\\s+\"([^\"]+)\""))
                    AddSteamRoot(candidates, visited, match.Groups[1].Value.Replace("\\\\", "\\").Replace('/', '\\'));
            }
            catch { }
        }

        private static void AddFromSteamApps(List<string> candidates, string steamRoot, string steamApps)
        {
            try
            {
                string manifest = Path.Combine(steamApps, "appmanifest_" + SteamAppId + ".acf");
                if (File.Exists(manifest))
                {
                    string text = File.ReadAllText(manifest);
                    Match match = Regex.Match(text, "\"installdir\"\\s+\"([^\"]+)\"");
                    if (match.Success)
                    {
                        string dir = Path.Combine(steamApps, "common", match.Groups[1].Value);
                        if (!candidates.Contains(dir)) candidates.Add(dir);
                    }
                }
                string fallback = Path.Combine(steamApps, "common", GameFolderName);
                if (!candidates.Contains(fallback)) candidates.Add(fallback);
            }
            catch { }
        }
    }

    // 模组前置（BepInEx 前置包）与「蓝图框选无上限」独立模组 DLL 的安装 / 卸载。
    // 两个 payload 内嵌在 EXE 资源里：ModPayload.BepInExPack.zip 与 ModPayload.FakutoriBlueprintUnlimited.dll。
    internal static class ModInstaller
    {
        public const string BepInExPackResource = "ModPayload.BepInExPack.zip";
        public const string PluginResource = "ModPayload.FakutoriBlueprintUnlimited.dll";
        public const string PluginFileName = "FakutoriBlueprintUnlimited.dll";
        public const string PluginConfigRelativePath = @"BepInEx\config\com.richard.fakutori.blueprintunlimited.cfg";
        private const string GuideFileName = "使用说明.txt";

        public static bool IsGameRunning()
        {
            try { return Process.GetProcessesByName("Fakutori").Length > 0; }
            catch { return false; }
        }

        public static bool IsBepInExInstalled(string gameDir)
        {
            if (string.IsNullOrWhiteSpace(gameDir)) return false;
            return File.Exists(Path.Combine(gameDir, "winhttp.dll")) && File.Exists(Path.Combine(gameDir, "BepInEx", "core", "BepInEx.dll"));
        }

        public static bool IsBlueprintModInstalled(string gameDir)
        {
            if (string.IsNullOrWhiteSpace(gameDir)) return false;
            return File.Exists(Path.Combine(gameDir, "BepInEx", "plugins", PluginFileName));
        }

        public static void InstallBepInEx(string gameDir)
        {
            if (string.IsNullOrWhiteSpace(gameDir)) throw new InvalidOperationException("游戏目录为空。");
            using (Stream stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(BepInExPackResource))
            {
                if (stream == null) throw new InvalidOperationException("缺少内置前置包资源。");
                using (ZipArchive archive = new ZipArchive(stream, ZipArchiveMode.Read))
                {
                    foreach (ZipArchiveEntry entry in archive.Entries)
                    {
                        string relative = entry.FullName.Replace('/', '\\').TrimStart('\\');
                        if (relative.Length == 0 || relative.EndsWith("\\")) continue;
                        if (relative.IndexOf("..", StringComparison.Ordinal) >= 0) continue;
                        if (relative.Equals(GuideFileName, StringComparison.OrdinalIgnoreCase)) continue;
                        string destination = Path.Combine(gameDir, relative);
                        Directory.CreateDirectory(Path.GetDirectoryName(destination));
                        entry.ExtractToFile(destination, true);
                    }
                }
            }
        }

        public static void UninstallBepInEx(string gameDir)
        {
            if (string.IsNullOrWhiteSpace(gameDir)) return;
            DeleteIfExists(Path.Combine(gameDir, "winhttp.dll"));
            DeleteIfExists(Path.Combine(gameDir, "doorstop_config.ini"));
            DeleteIfExists(Path.Combine(gameDir, ".doorstop_version"));
            string changelog = Path.Combine(gameDir, "changelog.txt");
            try
            {
                // 只删除 BepInEx 自带的 changelog.txt，避免误删用户自己的同名文件。
                if (File.Exists(changelog) && File.ReadAllText(changelog).IndexOf("BepInEx", StringComparison.Ordinal) >= 0) File.Delete(changelog);
            }
            catch { }
            string bepinexDir = Path.Combine(gameDir, "BepInEx");
            if (Directory.Exists(bepinexDir)) Directory.Delete(bepinexDir, true);
        }

        public static void InstallBlueprintMod(string gameDir)
        {
            if (string.IsNullOrWhiteSpace(gameDir)) throw new InvalidOperationException("游戏目录为空。");
            string plugins = Path.Combine(gameDir, "BepInEx", "plugins");
            Directory.CreateDirectory(plugins);
            using (Stream stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(PluginResource))
            {
                if (stream == null) throw new InvalidOperationException("缺少内置模组资源。");
                using (FileStream output = new FileStream(Path.Combine(plugins, PluginFileName), FileMode.Create, FileAccess.Write))
                    stream.CopyTo(output);
            }
        }

        public static void UninstallBlueprintMod(string gameDir)
        {
            if (string.IsNullOrWhiteSpace(gameDir)) return;
            DeleteIfExists(Path.Combine(gameDir, "BepInEx", "plugins", PluginFileName));
            DeleteIfExists(Path.Combine(gameDir, PluginConfigRelativePath));
        }

        internal static byte[] ReadPayloadBytes(string resourceName)
        {
            using (Stream stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(resourceName))
            {
                if (stream == null) return null;
                using (MemoryStream memory = new MemoryStream())
                {
                    stream.CopyTo(memory);
                    return memory.ToArray();
                }
            }
        }

        private static void DeleteIfExists(string path)
        {
            try { if (File.Exists(path)) File.Delete(path); } catch { }
        }
    }
}