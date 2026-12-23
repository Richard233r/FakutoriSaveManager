param([switch]$Verify, [switch]$PrepareResourcesOnly, [switch]$Package)
$ErrorActionPreference = 'Stop'
$projectRoot = $PSScriptRoot
$sourceDir = Join-Path $projectRoot 'src'
$outputDir = Join-Path $projectRoot 'bin'
New-Item -ItemType Directory -Path $outputDir -Force | Out-Null
# One version file drives the window title, about dialog and the package name.
$versionFile = Join-Path $projectRoot 'version.txt'
if (-not (Test-Path -LiteralPath $versionFile)) { Set-Content -LiteralPath $versionFile -Value '1.0.0' }
$version = ([IO.File]::ReadAllText($versionFile)).Trim()
$versionSource = Join-Path $sourceDir 'Version.g.cs'
$versionCode = @"
namespace FakutoriSaveManager
{
    internal static class AppVersion
    {
        internal const string Number = "$version";
        internal static string Label(bool english) { return (english ? "Fakutori Save Manager v" : "万物工厂存档管理器 v") + Number; }
        internal static string Label(string language) { return Label(language == "en-US"); }
    }
}
"@
[IO.File]::WriteAllText($versionSource, $versionCode, (New-Object System.Text.UTF8Encoding($false)))
Write-Host ('Version: ' + $version)
$compilerPath = Join-Path $projectRoot 'tools/roslyn/csc.exe'
$frameworkDir = Join-Path $env:WINDIR 'Microsoft.NET/Framework64/v4.0.30319'
$wpfDir = Join-Path $frameworkDir 'WPF'
$exePath = Join-Path $outputDir '万物工厂存档管理器.exe'
$compilerArgs = @('/nologo', '/langversion:latest', '/nullable:enable', '/nowarn:CS8618,CS8622,CS8600,CS8601,CS8602,CS8603,CS8604,CS8625,CS8632', '/target:winexe', '/platform:anycpu', '/optimize+', '/utf8output', '/codepage:65001', '/main:FakutoriSaveManager.Bootstrap', ('/out:' + $exePath))
foreach ($assembly in @('PresentationFramework.dll', 'PresentationCore.dll', 'WindowsBase.dll')) { $compilerArgs += '/reference:' + (Join-Path $wpfDir $assembly) }
$compilerArgs += '/reference:' + (Join-Path $frameworkDir 'System.Xaml.dll')
$compilerArgs += '/reference:System.Xml.Linq.dll'
$compilerArgs += '/reference:System.Windows.Forms.dll'
$compilerArgs += '/reference:System.Drawing.dll'
$compilerArgs += '/reference:' + (Join-Path $frameworkDir 'System.IO.Compression.dll')
$compilerArgs += '/reference:' + (Join-Path $frameworkDir 'System.IO.Compression.FileSystem.dll')
$fontPath = Join-Path $projectRoot 'assets/MiSans-Regular.ttf'
$fontResources = Join-Path $projectRoot 'work/FakutoriSaveManager.g.resources'
New-Item -ItemType Directory -Path (Split-Path $fontResources) -Force | Out-Null
$writer = New-Object System.Resources.ResourceWriter($fontResources)
$fontStream = [IO.File]::OpenRead($fontPath)
try { $writer.AddResource('resources/fonts/misans-regular.ttf', $fontStream, $true); $writer.Generate() } finally { $writer.Dispose(); $fontStream.Dispose() }
$compilerArgs += '/resource:' + $fontResources + ',' + [IO.Path]::GetFileNameWithoutExtension($exePath) + '.g.resources'
$iconPath = Join-Path $projectRoot 'assets/AppIcon.ico'
$compilerArgs += '/win32icon:' + $iconPath
$compilerArgs += '/resource:' + $iconPath + ',Assets.AppIcon.ico'
foreach($notice in Get-ChildItem -LiteralPath (Join-Path $projectRoot 'licenses') -File){ $compilerArgs += '/resource:' + $notice.FullName + ',Licenses.' + $notice.Name }
# 模组 payload：内嵌 BepInEx 前置包与蓝图框选无上限独立 DLL，供「模组」分栏的开关安装/卸载。
$payloadDir = Join-Path $projectRoot 'payload'
foreach ($payload in Get-ChildItem -LiteralPath $payloadDir -File) { $compilerArgs += '/resource:' + $payload.FullName + ',ModPayload.' + $payload.Name }
foreach ($library in Get-ChildItem -LiteralPath (Join-Path $projectRoot 'lib') -Filter '*.dll') {
    $compilerArgs += '/reference:' + $library.FullName
    $compilerArgs += '/resource:' + $library.FullName + ',Dependencies.' + $library.Name
}
foreach ($file in @('MainWindow.xaml','Resources.xaml')) { $compilerArgs += '/resource:' + (Join-Path $sourceDir $file) + ',App.' + $file }
foreach ($page in Get-ChildItem -LiteralPath (Join-Path $sourceDir 'Pages') -Filter '*.xaml') { $compilerArgs += '/resource:' + $page.FullName + ',App.Pages.' + $page.Name }
foreach ($file in @('Bootstrap.cs','InstanceGuard.cs','App.cs','Version.g.cs','SavePage.cs','ModsPage.cs','ModInstall.cs','ModPackageInspector.cs','UiButtonHelper.cs','SettingsController.cs','SettingsRendering.cs','ChangelogDialog.cs','NotificationCenter.cs','NotificationController.cs')) { $compilerArgs += Join-Path $sourceDir $file }
if ($PrepareResourcesOnly) { return }
& $compilerPath @compilerArgs
if ($LASTEXITCODE -ne 0) { throw 'Build failed.' }
Write-Host ('Built: ' + $exePath)
if ($Verify) {
    $report = Join-Path $outputDir 'verification.txt'
    if(Test-Path -LiteralPath $report){ Remove-Item -LiteralPath $report }
    $process = Start-Process -FilePath $exePath -ArgumentList '--verify' -PassThru -WindowStyle Hidden
    if (-not $process.WaitForExit(30000)) { $process.Kill(); throw 'Verification timed out.' }
    if ($process.ExitCode -ne 0) { if(Test-Path -LiteralPath $report){Get-Content -LiteralPath $report}; $startupError = Join-Path ([IO.Path]::GetTempPath()) 'FakutoriSaveManager-startup-error.txt'; if(Test-Path -LiteralPath $startupError){Get-Content -LiteralPath $startupError}; throw ('Verification failed: ' + $process.ExitCode) }
    Get-Content -LiteralPath $report
}
if ($Package) {
    $packageDir = if ($env:FAKUTORI_SAVE_PACKAGE_DIR) { $env:FAKUTORI_SAVE_PACKAGE_DIR } else { Join-Path $projectRoot 'dist' }
    New-Item -ItemType Directory -Path $packageDir -Force | Out-Null
    # Standalone build: one EXE alone in its own versioned folder, nothing else inside.
    $standaloneDir = Join-Path $packageDir ('万物工厂存档管理器-v' + $version + '-独立版')
    if (Test-Path -LiteralPath $standaloneDir) { Remove-Item -LiteralPath $standaloneDir -Recurse -Force }
    New-Item -ItemType Directory -Path $standaloneDir -Force | Out-Null
    Copy-Item -LiteralPath $exePath -Destination (Join-Path $standaloneDir '万物工厂存档管理器.exe') -Force
    $guide = @"
万物工厂存档管理器 v$version

1. 本文件夹里只有 万物工厂存档管理器.exe，双击即可运行，不需要安装。
2. 界面库、依赖与 MiSans 字体全部内嵌在 EXE 内，同目录不需要任何 DLL、配置或字体。
3. 运行需要 Windows 自带的 .NET Framework 4.8（Windows 10 1803 及以上默认自带）。
4. 首页管理存档；左侧「模组」分栏用分页开关一键安装 / 卸载模组（安装包全部内嵌，不需要手动复制文件）。先完全退出游戏：
   · 「蓝图框选无上限」页：本作自带的「模组前置（BepInEx 前置包）」+「蓝图框选无上限」模组；
   · 「FakutoriModLoader」页：另一位作者的「加载器前置（FakutoriModLoader，含 FactoryMenu 管理器）」+「FactoryBlueprints（蓝图扩容）」。
   两套前置共用 BepInEx 目录，只能启用一套，切换时会确认后替换。装好加载器后启动游戏，主菜单「额外内容」与「退出」之间会出现「模组」按钮，用管理器查看 / 启停 / 配置模组。也可以把模组 .zip 拖进模组页的虚线框检测识别。「设置」分栏调整界面。
5. 作者：Richard阿辰

版权归属：本作归属 Richard阿辰，最终解释权归作者所有，任何人不得随意修改、转发或魔改。

哔哩哔哩：https://space.bilibili.com/17479419
"@
    [IO.File]::WriteAllText((Join-Path $standaloneDir '使用说明.txt'), $guide, (New-Object System.Text.UTF8Encoding($true)))
    Write-Host ('Standalone: ' + $standaloneDir)
}
