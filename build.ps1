param([string]$Output="PmcGroup1.exe")
$ErrorActionPreference = 'Stop'
Set-Location -LiteralPath $PSScriptRoot
$fx = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"
$compiler = "$fx\csc.exe"
& $compiler /nologo /target:winexe /platform:x64 /optimize+ /warnaserror "/out:$Output" "/reference:$env:WINDIR\Microsoft.NET\assembly\GAC_MSIL\System.Speech\v4.0_4.0.0.0__31bf3856ad364e35\System.Speech.dll" /reference:System.Web.Extensions.dll /reference:System.Drawing.dll /reference:System.Windows.Forms.dll /reference:System.Xaml.dll /reference:System.Xml.Linq.dll "/reference:$fx\WPF\WindowsBase.dll" "/reference:$fx\WPF\PresentationFramework.dll" "/reference:$fx\WPF\PresentationCore.dll" Surface.cs Guard.cs Tests.cs Dark.cs Layout.cs Studio.cs Cards.cs Editor.cs ChatGpt.cs ChatCard.cs Sensors.cs MonitorCards.cs Dash.cs Gallery.cs EdgeMotion.cs Dock.cs Flow.cs Insights.cs Attention.cs DesktopRate.cs Glass.cs Usage.cs Combined.cs Requests.cs Review.cs WidgetCode.cs Author.cs DesignData.cs Design.cs Designer.cs DesignTests.cs ReplyComposer.cs
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

