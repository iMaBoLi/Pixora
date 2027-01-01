# The Pixora builder window. Start it with build.cmd in the project root.
# It reuses the app's own theme files, so both look the same.
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName PresentationFramework, PresentationCore, WindowsBase

$root = Split-Path -Parent $PSScriptRoot
$app = Join-Path $root 'src\Pixora'
$dist = Join-Path $root 'dist'
$publish = Join-Path $root 'publish'

function Read-Dictionary([string]$name) {
    $text = [IO.File]::ReadAllText((Join-Path $app "UI\Themes\$name.xaml"))
    $fonts = ([Uri]((Join-Path $app 'Assets\Fonts') + '\')).AbsoluteUri
    $text = $text.Replace('pack://application:,,,/Assets/Fonts/', [Security.SecurityElement]::Escape($fonts))
    return [Windows.Markup.XamlReader]::Parse($text)
}

[xml]$layout = @'
<Window xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
        xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
        Title="Pixora Builder" Width="600" Height="680" MinWidth="520" MinHeight="620"
        WindowStartupLocation="CenterScreen">
    <DockPanel Margin="24">
        <StackPanel DockPanel.Dock="Top">
            <StackPanel Orientation="Horizontal">
                <Image x:Name="Logo" Width="52" Height="52"/>
                <StackPanel Margin="14,0,0,0" VerticalAlignment="Center">
                    <TextBlock Text="Pixora Builder" FontSize="24" FontWeight="Bold"/>
                    <TextBlock x:Name="Subtitle" Foreground="{DynamicResource Muted}"/>
                </StackPanel>
            </StackPanel>

            <Border Style="{DynamicResource Card}" Margin="0,20,0,10">
                <StackPanel>
                    <CheckBox x:Name="Installer" IsChecked="True" Content="Installer (a single setup.exe)"/>
                    <CheckBox x:Name="Zip" IsChecked="True" Content="Portable zip (no installation)"/>
                </StackPanel>
            </Border>

            <Border Style="{DynamicResource Card}">
                <StackPanel>
                    <Border x:Name="StepSdk" CornerRadius="8" Padding="10,5"><TextBlock Text="Prepare the .NET SDK"/></Border>
                    <Border x:Name="StepBuild" CornerRadius="8" Padding="10,5"><TextBlock Text="Build Pixora.exe"/></Border>
                    <Border x:Name="StepRuntime" CornerRadius="8" Padding="10,5"><TextBlock Text="Add the Visual C++ runtime"/></Border>
                    <Border x:Name="StepPackage" CornerRadius="8" Padding="10,5"><TextBlock Text="Package the files"/></Border>
                </StackPanel>
            </Border>

            <ProgressBar x:Name="Progress" Maximum="4" Margin="0,4,0,10"/>
            <TextBlock x:Name="Status" TextWrapping="Wrap" Margin="0,0,0,10" AutomationProperties.LiveSetting="Polite"
                       Text="Ready. The first build needs an internet connection."/>
        </StackPanel>

        <WrapPanel DockPanel.Dock="Bottom" Margin="0,14,0,0">
            <Button x:Name="Build" Content="Build" Style="{DynamicResource PrimaryButton}" MinWidth="130" Margin="0,0,8,0"/>
            <Button x:Name="Cancel" Content="Cancel" IsEnabled="False" Margin="0,0,8,0"/>
            <Button x:Name="Open" Content="Open output folder" IsEnabled="False"/>
        </WrapPanel>

        <TextBox x:Name="Output" IsReadOnly="True" FontFamily="Consolas" FontSize="11.5" TextWrapping="Wrap"
                 VerticalScrollBarVisibility="Auto" AutomationProperties.Name="Build log"/>
    </DockPanel>
</Window>
'@

$window = [Windows.Markup.XamlReader]::Load((New-Object System.Xml.XmlNodeReader $layout))

$theme = 'Dark'
$personalize = Get-ItemProperty 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize' -ErrorAction SilentlyContinue
if ($personalize.AppsUseLightTheme -eq 1) { $theme = 'Light' }
$window.Resources.MergedDictionaries.Add((Read-Dictionary $theme))
$window.Resources.MergedDictionaries.Add((Read-Dictionary 'Styles'))
$window.Style = $window.FindResource('AppWindow')

$ui = @{}
foreach ($name in 'Logo', 'Subtitle', 'Installer', 'Zip', 'StepSdk', 'StepBuild', 'StepRuntime', 'StepPackage', 'Progress', 'Status', 'Build', 'Cancel', 'Open', 'Output') {
    $ui[$name] = $window.FindName($name)
}

$version = ([xml](Get-Content (Join-Path $app 'Pixora.csproj'))).Project.PropertyGroup.Version
$ui.Subtitle.Text = "Create version $version on this PC"
$icon = New-Object Windows.Media.Imaging.BitmapImage ([Uri](Join-Path $root 'assets\icon.png'))
$ui.Logo.Source = $icon
$window.Icon = $icon

$state = @{ Process = $null; Log = $null; Position = 0; Rest = ''; Step = $null; Count = 0; Warning = $null; Error = $null }
$steps = 'sdk', 'build', 'runtime', 'package'

function Set-Step([string]$name, [string]$look) {
    $border = $ui["Step$name"]
    $text = $border.Child
    $border.ClearValue([Windows.Controls.Border]::BackgroundProperty)
    $text.ClearValue([Windows.Controls.TextBlock]::ForegroundProperty)
    $text.FontWeight = 'Normal'
    if ($look -eq 'active') {
        # The highlighter marks the current step, like the selected page in the app.
        $border.SetResourceReference([Windows.Controls.Border]::BackgroundProperty, 'Marker')
        $text.SetResourceReference([Windows.Controls.TextBlock]::ForegroundProperty, 'OnMarker')
        $text.FontWeight = 'Bold'
    }
    elseif ($look -eq 'done') { $text.SetResourceReference([Windows.Controls.TextBlock]::ForegroundProperty, 'Link') }
    elseif ($look -eq 'failed') { $text.SetResourceReference([Windows.Controls.TextBlock]::ForegroundProperty, 'Danger') }
}

function Read-Log {
    if (-not (Test-Path $state.Log)) { return }
    $stream = New-Object IO.FileStream $state.Log, 'Open', 'Read', 'ReadWrite'
    try {
        [void]$stream.Seek($state.Position, 'Begin')
        $reader = New-Object IO.StreamReader $stream, ([Console]::OutputEncoding)
        $text = $state.Rest + $reader.ReadToEnd()
        $state.Position = $stream.Position
    }
    finally { $stream.Dispose() }

    $lines = $text -split "`n"
    $state.Rest = $lines[$lines.Length - 1]
    for ($i = 0; $i -lt $lines.Length - 1; $i++) {
        $line = $lines[$i].TrimEnd("`r")
        if ($line -match '^##STEP (\w+)') {
            if ($state.Step) { Set-Step $state.Step 'done'; $state.Count++ }
            $state.Step = $Matches[1]
            Set-Step $state.Step 'active'
            $ui.Progress.Value = $state.Count
            $ui.Status.Text = $ui["Step$($state.Step)"].Child.Text + '...'
        }
        elseif ($line -match '^##WARN (.*)') { $state.Warning = $Matches[1] }
        elseif ($line -match '^##ERROR (.*)') { $state.Error = $Matches[1] }
        elseif ($line -ne '##DONE') { $ui.Output.AppendText($line + "`r`n"); $ui.Output.ScrollToEnd() }
    }
}

function Stop-Build {
    if ($state.Process -and -not $state.Process.HasExited) {
        # /T also stops the compiler processes started by the build.
        & taskkill.exe /PID $state.Process.Id /T /F | Out-Null
    }
}

function Complete-Build([string]$message, [bool]$ok) {
    $timer.Stop()
    if ($state.Step) {
        if ($ok) { Set-Step $state.Step 'done'; $ui.Progress.Value = 4 }
        else { Set-Step $state.Step 'failed' }
    }
    $ui.Status.Text = $message
    $ui.Build.IsEnabled = $true
    $ui.Build.Content = 'Build again'
    $ui.Cancel.IsEnabled = $false
    $ui.Installer.IsEnabled = $true
    $ui.Zip.IsEnabled = $true
    $ui.Open.IsEnabled = $ok
    $state.Process = $null
}

$timer = New-Object Windows.Threading.DispatcherTimer
$timer.Interval = [TimeSpan]::FromMilliseconds(300)
$timer.Add_Tick({
    try {
        $finished = $state.Process.HasExited
        Read-Log
        if (-not $finished) { return }
        if ($state.Process.ExitCode -eq 0) {
            $message = 'Done. Your files are in the output folder.'
            if (-not ($ui.Installer.IsChecked -or $ui.Zip.IsChecked)) { $message = 'Done. Pixora.exe is in the publish folder.' }
            if ($state.Warning) { $message = "Built with a warning: $($state.Warning)" }
            Complete-Build $message $true
        }
        else {
            $message = $state.Error
            if (-not $message) { $message = 'The build failed. See the log below.' }
            Complete-Build $message $false
        }
    }
    catch { Complete-Build "The builder stopped: $($_.Exception.Message)" $false }
})

$ui.Build.Add_Click({
    try {
        foreach ($name in $steps) { Set-Step $name 'idle' }
        $ui.Output.Clear()
        $ui.Progress.Value = 0
        $state.Position = 0; $state.Rest = ''; $state.Step = $null; $state.Count = 0; $state.Warning = $null; $state.Error = $null
        $state.Log = Join-Path $env:TEMP "pixora-build-$PID.log"
        Remove-Item $state.Log -Force -ErrorAction SilentlyContinue

        $arguments = "-NoProfile -ExecutionPolicy Bypass -File `"$(Join-Path $PSScriptRoot 'build-worker.ps1')`""
        if ($ui.Installer.IsChecked) { $arguments += ' -Installer' }
        if ($ui.Zip.IsChecked) { $arguments += ' -Zip' }
        $state.Process = Start-Process powershell.exe -ArgumentList $arguments -PassThru -WindowStyle Hidden `
            -RedirectStandardOutput $state.Log -RedirectStandardError "$($state.Log).err"
        # Windows PowerShell only reports ExitCode if the handle was opened while the process ran.
        $null = $state.Process.Handle

        $ui.Build.IsEnabled = $false
        $ui.Cancel.IsEnabled = $true
        $ui.Open.IsEnabled = $false
        $ui.Installer.IsEnabled = $false
        $ui.Zip.IsEnabled = $false
        $ui.Status.Text = 'Starting...'
        $timer.Start()
    }
    catch { $ui.Status.Text = "Could not start the build: $($_.Exception.Message)" }
})

$ui.Cancel.Add_Click({
    Stop-Build
    Complete-Build 'Build canceled.' $false
})

$ui.Open.Add_Click({
    $folder = $publish
    if ($ui.Installer.IsChecked -or $ui.Zip.IsChecked) { $folder = $dist }
    Start-Process explorer.exe -ArgumentList "`"$folder`""
})

$window.Add_Closed({ $timer.Stop(); Stop-Build })
[void]$window.ShowDialog()
