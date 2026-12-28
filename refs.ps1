$ErrorActionPreference = "Stop"
$fw = Join-Path ([Environment]::GetFolderPath('Windows')) 'Microsoft.NET\Framework64\v4.0.30319'
$csc = Join-Path $fw 'csc.exe'
$refs = @('/nologo','/codepage:65001','/optimize+','/platform:anycpu','/r:System.dll','/r:System.Core.dll','/r:System.Xaml.dll','/r:System.Drawing.dll','/r:System.Windows.Forms.dll','/r:System.Security.dll','/r:System.Xml.dll',"/r:$fw\WPF\WindowsBase.dll","/r:$fw\WPF\PresentationFramework.dll","/r:$fw\WPF\PresentationCore.dll")
# System Windows Runtime metadata ships with Windows 11. No SDK, NuGet or downloads.
$meta=Join-Path $env:windir 'System32\WinMetadata'
$refs += @("/r:$meta\Windows.UI.winmd")
$refs += @("/r:$fw\System.Runtime.WindowsRuntime.dll")
$refs += @("/r:$fw\System.Runtime.dll","/r:$fw\System.Threading.Tasks.dll","/r:$fw\System.Runtime.InteropServices.WindowsRuntime.dll","/r:$meta\Windows.Media.winmd","/r:$meta\Windows.Graphics.winmd","/r:$meta\Windows.Foundation.winmd","/r:$meta\Windows.Globalization.winmd","/r:$meta\Windows.Storage.winmd")
