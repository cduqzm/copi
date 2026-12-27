param([string]$Shots)
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Windows.Forms, System.Drawing
Add-Type @'
using System;
using System.Runtime.InteropServices;
public static class U {
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern IntPtr FindWindow(string c, string t);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern IntPtr FindWindowEx(IntPtr p, IntPtr a, string c, string t);
    [DllImport("user32.dll")] public static extern bool PostMessage(IntPtr w, int m, IntPtr a, IntPtr b);
    [DllImport("user32.dll")] public static extern void keybd_event(byte k, byte s, uint f, UIntPtr e);
    [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr w, out R r);
    [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] public static extern bool SetCursorPos(int x, int y);
    public struct R { public int L, T, Right, B; }
}
'@
function Wait-Window($title, [bool]$there = $true) {
    foreach ($i in 1..60) {
        [System.Windows.Forms.Application]::DoEvents()
        $w = [U]::FindWindow([NullString]::Value, $title)
        if (($w -ne [IntPtr]::Zero) -eq $there) { return $w }
        Start-Sleep -Milliseconds 50
    }
    throw "window '$title' expected=$there"
}
function Send-Hotkey {
    foreach ($k in 0x5B, 0x10, 0x43) { [U]::keybd_event($k, 0, 0, [UIntPtr]::Zero) }
    foreach ($k in 0x43, 0x10, 0x5B) { [U]::keybd_event($k, 0, 2, [UIntPtr]::Zero) }
}
function Assert($ok, $what) { if (-not $ok) { throw "FAIL $what" }; "ok   $what" }

$exe = Join-Path $PSScriptRoot 'copi.exe'
if (-not (Get-Process copi -ErrorAction SilentlyContinue)) { Start-Process $exe '/background'; Start-Sleep 1 }
$before = [System.Windows.Forms.Clipboard]::GetText()
$all = [System.Windows.Forms.SystemInformation]::VirtualScreen
$cases = @(
    @{ Hex = '#F6C324'; Button = 'Copy color'; Copied = '#F6C324' },
    @{ Hex = '#0A0B0C'; Button = 'rgb(10, 11, 12)'; Copied = 'rgb(10, 11, 12)' },
    @{ Hex = '#FFFFFF'; Button = '#FFFFFF'; Copied = '#FFFFFF' })
$form = New-Object System.Windows.Forms.Form -Property @{ FormBorderStyle = 'None'; StartPosition = 'Manual'; TopMost = $true; ShowInTaskbar = $false; Text = 'copi test'; BackColor = 'Gray' }
$pixel = New-Object System.Windows.Forms.Panel -Property @{ Bounds = New-Object System.Drawing.Rectangle 20, 20, 1, 1 }
$form.Controls.Add($pixel)
$mouse = [System.Windows.Forms.Cursor]::Position
try {
    $n = 0
    foreach ($screen in [System.Windows.Forms.Screen]::AllScreens) {
        $case = $cases[$n % 3]
        $pixel.BackColor = [System.Drawing.ColorTranslator]::FromHtml($case.Hex)
        $corner = New-Object System.Drawing.Point ($screen.Bounds.Right - 60), ($screen.Bounds.Bottom - 60)
        if ($n % 2) { $corner = New-Object System.Drawing.Point ($screen.Bounds.Left + 20), ($screen.Bounds.Top + 20) }
        $form.Bounds = New-Object System.Drawing.Rectangle $corner, (New-Object System.Drawing.Size 40, 40)
        $form.Show(); $form.Refresh(); [System.Windows.Forms.Application]::DoEvents(); Start-Sleep -Milliseconds 250

        Send-Hotkey
        $picker = Wait-Window 'copi picker'
        Start-Sleep -Milliseconds 150
        Assert ([U]::GetForegroundWindow() -eq $picker) "$($screen.DeviceName) hotkey opens the picker in front"
        $x = $corner.X + 20 - $all.X; $y = $corner.Y + 20 - $all.Y
        [void][U]::SetCursorPos($corner.X + 20, $corner.Y + 20); Start-Sleep -Milliseconds 150
        $side = if ($n % 2) { 1 } else { -1 }
        $seen = New-Object System.Drawing.Bitmap 11, 1
        $g = [System.Drawing.Graphics]::FromImage($seen); $g.CopyFromScreen($corner.X + 20 + 85 * $side, $corner.Y + 20 + 85 * $side, 0, 0, $seen.Size); $g.Dispose()
        Assert ('#{0:X6}' -f ($seen.GetPixel(0, 0).ToArgb() -band 0xFFFFFF) -eq $case.Hex -and '#{0:X6}' -f ($seen.GetPixel(10, 0).ToArgb() -band 0xFFFFFF) -eq '#808080') "$($screen.DeviceName) lens centers the pixel under the cursor"
        if ($Shots) {
            $b = New-Object System.Drawing.Bitmap 340, 340
            $g = [System.Drawing.Graphics]::FromImage($b); $g.CopyFromScreen($corner.X - 150, $corner.Y - 150, 0, 0, $b.Size)
            $b.Save((Join-Path $Shots "lens$n.png")); $g.Dispose(); $b.Dispose()
        }
        [void][U]::PostMessage($picker, 0x0202, [IntPtr]::Zero, [IntPtr](($y -shl 16) -bor $x))
        $chip = Wait-Window "copi $($case.Hex)"
        [void](Wait-Window 'copi picker' $false)
        Assert $true "$($screen.DeviceName) click reads $($case.Hex)"
        $r = New-Object U+R; [void][U]::GetWindowRect($chip, [ref]$r)
        $rect = [System.Drawing.Rectangle]::FromLTRB($r.L, $r.T, $r.Right, $r.B)
        Assert ($screen.WorkingArea.Contains($rect)) "$($screen.DeviceName) overlay fits on the screen $rect"
        if ($Shots) {
            Start-Sleep -Milliseconds 200
            $b = New-Object System.Drawing.Bitmap ($rect.Width + 48), ($rect.Height + 48)
            $g = [System.Drawing.Graphics]::FromImage($b); $g.CopyFromScreen($rect.X - 24, $rect.Y - 24, 0, 0, $b.Size)
            $b.Save((Join-Path $Shots "chip$n.png")); $g.Dispose(); $b.Dispose()
        }
        $button = [U]::FindWindowEx($chip, [IntPtr]::Zero, [NullString]::Value, $case.Button)
        [void][U]::PostMessage($button, 0x00F5, [IntPtr]::Zero, [IntPtr]::Zero)
        [void](Wait-Window "copi $($case.Hex)" $false)
        Assert ([System.Windows.Forms.Clipboard]::GetText() -eq $case.Copied) "$($screen.DeviceName) copies $($case.Copied)"
        $n++
    }
    Send-Hotkey; [void](Wait-Window 'copi picker'); Start-Sleep -Milliseconds 150
    [System.Windows.Forms.SendKeys]::SendWait('{ESC}')
    [void](Wait-Window 'copi picker' $false)
    Assert $true 'escape cancels'
    foreach ($i in 1..10) { Send-Hotkey; Start-Sleep -Milliseconds 120 }
    [void](Wait-Window 'copi picker'); [System.Windows.Forms.SendKeys]::SendWait('{ESC}')
    [void](Wait-Window 'copi picker' $false)
    Assert ([bool](Get-Process copi)) 'survives pressing the shortcut 10 times'
}
finally {
    [void][U]::SetCursorPos($mouse.X, $mouse.Y)
    $form.Dispose()
    if ($before) { [System.Windows.Forms.Clipboard]::SetText($before) }
}
