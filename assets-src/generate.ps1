# Renders the SVG sources in this folder into the PNG/ICO assets the app uses.
# Requires only Windows + Microsoft Edge (used headless as the SVG rasterizer).
#
#   powershell -ExecutionPolicy Bypass -File assets-src\generate.ps1
#
# Because a headless screenshot has no alpha channel, each SVG is rendered
# twice (over black and over white) and the true RGBA image is recovered by
# un-compositing the pair. This also lets us verify the printer art contains
# no pure-black pixels, which matters because the app window treats pure
# black as transparent (TransparencyKey).

$ErrorActionPreference = 'Stop'
$srcDir = $PSScriptRoot
$assetsDir = Join-Path (Split-Path $srcDir -Parent) 'Assets'
New-Item -ItemType Directory -Force $assetsDir | Out-Null

$edge = @(
    "$env:ProgramFiles\Microsoft\Edge\Application\msedge.exe",
    "${env:ProgramFiles(x86)}\Microsoft\Edge\Application\msedge.exe"
) | Where-Object { Test-Path $_ } | Select-Object -First 1
if (-not $edge) { throw 'Microsoft Edge not found; it is required to rasterize the SVG sources.' }

Add-Type -AssemblyName System.Drawing
Add-Type -TypeDefinition @'
using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

public static class AlphaRecovery
{
    // Given renders of the same art over black and over white, recover RGBA:
    //   C_black = a*C           =>  a = 1 - (C_white - C_black)
    //   C_white = a*C + (1-a)   =>  C = C_black / a
    public static void Unmix(string blackPath, string whitePath, string outPath)
    {
        using (Bitmap b = new Bitmap(blackPath))
        using (Bitmap w = new Bitmap(whitePath))
        using (Bitmap o = new Bitmap(b.Width, b.Height, PixelFormat.Format32bppArgb))
        {
            Rectangle rect = new Rectangle(0, 0, b.Width, b.Height);
            BitmapData db = b.LockBits(rect, ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
            BitmapData dw = w.LockBits(rect, ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
            BitmapData dOut = o.LockBits(rect, ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb);
            int n = Math.Abs(db.Stride) * b.Height;
            byte[] pb = new byte[n];
            byte[] pw = new byte[n];
            byte[] po = new byte[n];
            Marshal.Copy(db.Scan0, pb, 0, n);
            Marshal.Copy(dw.Scan0, pw, 0, n);
            for (int i = 0; i < n; i += 4)
            {
                int a = 255 - (((pw[i + 2] - pb[i + 2]) + (pw[i + 1] - pb[i + 1]) + (pw[i] - pb[i])) / 3);
                if (a <= 0)
                {
                    po[i] = po[i + 1] = po[i + 2] = po[i + 3] = 0;
                    continue;
                }
                if (a > 255) a = 255;
                po[i] = (byte)Math.Min(255, pb[i] * 255 / a);
                po[i + 1] = (byte)Math.Min(255, pb[i + 1] * 255 / a);
                po[i + 2] = (byte)Math.Min(255, pb[i + 2] * 255 / a);
                po[i + 3] = (byte)a;
            }
            Marshal.Copy(po, 0, dOut.Scan0, n);
            b.UnlockBits(db);
            w.UnlockBits(dw);
            o.UnlockBits(dOut);
            o.Save(outPath, ImageFormat.Png);
        }
    }

    // Classic BMP-format icon entry (BITMAPINFOHEADER + bottom-up BGRA + AND mask).
    // Windows only reliably supports PNG-compressed entries at 256px; smaller
    // sizes must be plain DIBs or GDI+/older shell consumers fail to decode them.
    public static byte[] ToIcoBmpEntry(string pngPath)
    {
        using (Bitmap bmp = new Bitmap(pngPath))
        {
            int w = bmp.Width, h = bmp.Height;
            int andStride = ((w + 31) / 32) * 4;
            byte[] outBytes = new byte[40 + w * h * 4 + andStride * h];
            WriteInt(outBytes, 0, 40);          // biSize
            WriteInt(outBytes, 4, w);           // biWidth
            WriteInt(outBytes, 8, h * 2);       // biHeight: XOR + AND masks
            outBytes[12] = 1;                   // biPlanes
            outBytes[14] = 32;                  // biBitCount
            WriteInt(outBytes, 20, w * h * 4 + andStride * h); // biSizeImage
            BitmapData d = bmp.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
            int stride = Math.Abs(d.Stride);
            byte[] px = new byte[stride * h];
            Marshal.Copy(d.Scan0, px, 0, px.Length);
            bmp.UnlockBits(d);
            int o = 40;
            for (int y = h - 1; y >= 0; y--)    // DIB rows are bottom-up
            {
                Buffer.BlockCopy(px, y * stride, outBytes, o, w * 4);
                o += w * 4;
            }
            // AND mask stays all-zero: the 32bpp alpha channel governs shape.
            return outBytes;
        }
    }

    private static void WriteInt(byte[] b, int off, int v)
    {
        b[off] = (byte)v;
        b[off + 1] = (byte)(v >> 8);
        b[off + 2] = (byte)(v >> 16);
        b[off + 3] = (byte)(v >> 24);
    }

    // The app's TransparencyKey would punch holes at any pure-black pixel.
    public static int CountPureBlackOpaque(string path)
    {
        using (Bitmap bmp = new Bitmap(path))
        {
            Rectangle rect = new Rectangle(0, 0, bmp.Width, bmp.Height);
            BitmapData d = bmp.LockBits(rect, ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
            int n = Math.Abs(d.Stride) * bmp.Height;
            byte[] p = new byte[n];
            Marshal.Copy(d.Scan0, p, 0, n);
            bmp.UnlockBits(d);
            int count = 0;
            for (int i = 0; i < n; i += 4)
            {
                if (p[i + 3] == 255 && p[i] == 0 && p[i + 1] == 0 && p[i + 2] == 0) count++;
            }
            return count;
        }
    }
}
'@ -ReferencedAssemblies System.Drawing

function Invoke-SvgRender {
    param(
        [Parameter(Mandatory)][string]$SvgPath,
        [Parameter(Mandatory)][int]$Width,
        [Parameter(Mandatory)][int]$Height,
        [Parameter(Mandatory)][string]$OutPng
    )
    $work = Join-Path $env:TEMP ("svgrender_" + [guid]::NewGuid().ToString('n'))
    New-Item -ItemType Directory $work | Out-Null
    try {
        Copy-Item $SvgPath (Join-Path $work 'art.svg')
        foreach ($bg in 'black', 'white') {
            $wrapper = Join-Path $work "wrap_$bg.html"
            $html = "<!doctype html><html><head><meta charset='utf-8'></head>" +
                    "<body style='margin:0;background:$bg'>" +
                    "<img src='art.svg' style='display:block;width:${Width}px;height:${Height}px'></body></html>"
            Set-Content -Path $wrapper -Value $html -Encoding utf8
            $shot = Join-Path $work "shot_$bg.png"
            $wrapperUrl = 'file:///' + ($wrapper -replace '\\', '/')
            $edgeArgs = @(
                '--headless', '--disable-gpu', '--force-device-scale-factor=1',
                '--no-first-run', "--user-data-dir=$work\profile",
                "--window-size=$Width,$Height", "--screenshot=$shot",
                $wrapperUrl
            )
            # Occasionally Edge fails to grab its profile singleton on first spawn;
            # a second attempt with a fresh profile dir is reliable.
            $exitCode = -1
            foreach ($attempt in 1, 2) {
                $edgeArgs[4] = "--user-data-dir=$work\profile_$bg$attempt"
                $p = Start-Process -FilePath $edge -ArgumentList $edgeArgs -Wait -PassThru -WindowStyle Hidden
                $exitCode = $p.ExitCode
                if (Test-Path $shot) { break }
                Start-Sleep -Milliseconds 500
            }
            if (-not (Test-Path $shot)) { throw "Edge produced no screenshot for $SvgPath over $bg (exit $exitCode)" }
        }
        [AlphaRecovery]::Unmix((Join-Path $work 'shot_black.png'), (Join-Path $work 'shot_white.png'), $OutPng)
        Write-Host "rendered $(Split-Path $SvgPath -Leaf) -> $(Split-Path $OutPng -Leaf) (${Width}x${Height})"
    }
    finally {
        Remove-Item $work -Recurse -Force -ErrorAction SilentlyContinue
    }
}

function New-IcoFromPngs {
    param(
        [Parameter(Mandatory)][string[]]$PngPaths,
        [Parameter(Mandatory)][string]$OutIco
    )
    $entries = foreach ($p in $PngPaths) {
        $bmp = [System.Drawing.Bitmap]::new($p)
        $w = $bmp.Width
        $h = $bmp.Height
        $bmp.Dispose()
        # PNG data is only reliably supported for the 256px entry.
        [byte[]]$data = $null
        if ($w -ge 256) { $data = [System.IO.File]::ReadAllBytes($p) }
        else { $data = [AlphaRecovery]::ToIcoBmpEntry($p) }
        @{ W = $w; H = $h; Data = $data }
    }
    $ms = [System.IO.MemoryStream]::new()
    $bw = [System.IO.BinaryWriter]::new($ms)
    $bw.Write([uint16]0); $bw.Write([uint16]1); $bw.Write([uint16]$entries.Count)
    $offset = 6 + 16 * $entries.Count
    foreach ($e in $entries) {
        $bw.Write([byte]$(if ($e.W -ge 256) { 0 } else { $e.W }))
        $bw.Write([byte]$(if ($e.H -ge 256) { 0 } else { $e.H }))
        $bw.Write([byte]0); $bw.Write([byte]0)      # palette, reserved
        $bw.Write([uint16]1); $bw.Write([uint16]32) # planes, bpp
        $bw.Write([uint32]$e.Data.Length); $bw.Write([uint32]$offset)
        $offset += $e.Data.Length
    }
    foreach ($e in $entries) { $bw.Write([byte[]]$e.Data) }
    $bw.Flush()
    [System.IO.File]::WriteAllBytes($OutIco, $ms.ToArray())
    $bw.Dispose(); $ms.Dispose()
    Write-Host "packed $(Split-Path $OutIco -Leaf) with sizes: $(($entries | ForEach-Object { $_.W }) -join ', ')"
}

# ---- printer skin ----
Invoke-SvgRender -SvgPath (Join-Path $srcDir 'printer.svg') -Width 1110 -Height 799 -OutPng (Join-Path $assetsDir 'printer.png')
$black = [AlphaRecovery]::CountPureBlackOpaque((Join-Path $assetsDir 'printer.png'))
if ($black -gt 0) { throw "printer.png contains $black pure-black pixels; they would be keyed transparent by the app." }
Write-Host 'printer.png: no pure-black pixels (TransparencyKey-safe)'

# ---- tape label ----
Invoke-SvgRender -SvgPath (Join-Path $srcDir 'tape_label.svg') -Width 561 -Height 369 -OutPng (Join-Path $assetsDir 'tape_label.png')

# ---- app icon ----
$iconWork = Join-Path $env:TEMP ("icoparts_" + [guid]::NewGuid().ToString('n'))
New-Item -ItemType Directory $iconWork | Out-Null
try {
    $parts = foreach ($size in 256, 64, 48, 32, 16) {
        $part = Join-Path $iconWork "icon_$size.png"
        Invoke-SvgRender -SvgPath (Join-Path $srcDir 'icon.svg') -Width $size -Height $size -OutPng $part
        $part
    }
    New-IcoFromPngs -PngPaths $parts -OutIco (Join-Path $assetsDir 'app_icon.ico')
}
finally {
    Remove-Item $iconWork -Recurse -Force -ErrorAction SilentlyContinue
}

Write-Host 'done.'

