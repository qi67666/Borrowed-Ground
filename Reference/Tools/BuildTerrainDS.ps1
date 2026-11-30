# Don't Starve style terrain pipeline (ASCII-only for PowerShell 5).
# 1) Ground textures -> 1024 seamless world-space textures.
# 2) 16 marching-squares edge masks (256px): wavy edge + ink outline + outer shadow lip.
# 3) Top-down composite preview using the same math as the Unity shader.
param(
    [string]$Textures,   # "grass=path,dirt=path,..." in priority order (lowest first)
    [string]$OutTex,
    [string]$OutMask,
    [string]$PreviewDir,
    [int]$TexSize = 1024,
    [int]$MaskSize = 256
)
Add-Type -AssemblyName System.Drawing
$code = @'
using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

public class Img
{
    public int W, H; public int[] P;
    public Img(int w, int h) { W = w; H = h; P = new int[w * h]; }
    public static Img FromBitmap(Bitmap b)
    {
        Img img = new Img(b.Width, b.Height);
        BitmapData d = b.LockBits(new Rectangle(0, 0, b.Width, b.Height), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
        Marshal.Copy(d.Scan0, img.P, 0, img.P.Length); b.UnlockBits(d); return img;
    }
    public Bitmap ToBitmap()
    {
        Bitmap b = new Bitmap(W, H, PixelFormat.Format32bppArgb);
        BitmapData d = b.LockBits(new Rectangle(0, 0, W, H), ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb);
        Marshal.Copy(P, 0, d.Scan0, P.Length); b.UnlockBits(d); return b;
    }
    public static int Pack(float a, float r, float g, float b)
    {
        return (C(a) << 24) | (C(r) << 16) | (C(g) << 8) | C(b);
    }
    static int C(float v) { return Math.Max(0, Math.Min(255, (int)(v * 255f + 0.5f))); }
    public float A(int i) { return ((P[i] >> 24) & 255) / 255f; }
    public float R(int i) { return ((P[i] >> 16) & 255) / 255f; }
    public float G(int i) { return ((P[i] >> 8) & 255) / 255f; }
    public float B(int i) { return (P[i] & 255) / 255f; }
}

public static class Terrain
{
    // ---------- seamless ----------
    static int BestShift(Img s, bool alongX)
    {
        int n = alongX ? s.W : s.H, best = n / 2; double bestCost = double.MaxValue;
        for (int k = n / 3; k <= n * 2 / 3; k++)
        {
            double cost = 0;
            for (int t = 0; t < n; t += 2)
            {
                int i0 = alongX ? t * s.W + k - 1 : (k - 1) * s.W + t;
                int i1 = alongX ? t * s.W + k : k * s.W + t;
                cost += Math.Abs(s.R(i0) - s.R(i1)) + Math.Abs(s.G(i0) - s.G(i1)) + Math.Abs(s.B(i0) - s.B(i1));
            }
            if (cost < bestCost) { bestCost = cost; best = k; }
        }
        return best;
    }

    public static Img Seamless(Img s, int ramp)
    {
        int sx = BestShift(s, true), sy = BestShift(s, false);
        Img o = new Img(s.W, s.H);
        for (int y = 0; y < s.H; y++)
        {
            for (int x = 0; x < s.W; x++)
            {
                int ex = Math.Min(x, s.W - 1 - x), ey = Math.Min(y, s.H - 1 - y);
                float t = Math.Max(Math.Max(0f, 1f - ex / (float)ramp), Math.Max(0f, 1f - ey / (float)ramp));
                t = t * t * (3f - 2f * t);
                int i = y * s.W + x, j = ((y + sy) % s.H) * s.W + (x + sx) % s.W;
                o.P[i] = Img.Pack(1f, s.R(i) + (s.R(j) - s.R(i)) * t, s.G(i) + (s.G(j) - s.G(i)) * t,
                    s.B(i) + (s.B(j) - s.B(i)) * t);
            }
        }
        return o;
    }

    // ---------- edge masks ----------
    const float NOISE_AMP = 0.5f;
    const float INK_PX = 4.5f;       // ink outline width (inside the edge)
    const float INK_VALUE = 0.16f;   // ink darkness (multiplies ground colour)
    const float SHADOW_PX = 16f;     // outer shadow lip width
    const float SHADOW_ALPHA = 0.42f;
    const float INNER_SHADE_PX = 22f; // soft inner darkening for turf thickness
    const float INNER_SHADE = 0.82f;

    static float Hash(int x, int y, int seed)
    {
        unchecked
        {
            uint h = (uint)(x * 374761393 + y * 668265263 + seed * 982451653);
            h = (h ^ (h >> 13)) * 1274126177u; h ^= h >> 16;
            return (h & 0xFFFFFF) / 16777215f;
        }
    }
    static float Sm(float t) { return t * t * (3f - 2f * t); }
    static float VNoise(float u, float v, int period, int seed)
    {
        float fx = u * period, fy = v * period;
        int ix = (int)Math.Floor(fx), iy = (int)Math.Floor(fy);
        float tx = Sm(fx - ix), ty = Sm(fy - iy);
        int x0 = ((ix % period) + period) % period, x1 = (x0 + 1) % period;
        int y0 = ((iy % period) + period) % period, y1 = (y0 + 1) % period;
        float a = Hash(x0, y0, seed), b = Hash(x1, y0, seed), c = Hash(x0, y1, seed), d = Hash(x1, y1, seed);
        float top = a + (b - a) * tx, bot = c + (d - c) * tx;
        return top + (bot - top) * ty;
    }
    static float Fbm(float u, float v, int seed)
    {
        return VNoise(u, v, 2, seed) * 0.42f + VNoise(u, v, 4, seed + 3) * 0.28f
            + VNoise(u, v, 8, seed + 7) * 0.17f + VNoise(u, v, 20, seed + 11) * 0.13f;
    }
    // u,v in tile space [0,1]; v grows downward (image space).
    static float Field(int mask, float u, float v, int seed)
    {
        float tl = (mask & 1) != 0 ? 1f : 0f, tr = (mask & 2) != 0 ? 1f : 0f;
        float bl = (mask & 4) != 0 ? 1f : 0f, br = (mask & 8) != 0 ? 1f : 0f;
        float uu = Sm(u), vv = Sm(v);
        float top = tl + (tr - tl) * uu, bot = bl + (br - bl) * uu;
        return top + (bot - top) * vv + (Fbm(u, v, seed) - 0.5f) * NOISE_AMP - 0.5f;
    }

    // Returns ARGB mask: rgb = multiplier for ground colour, a = coverage.
    public static Img Mask(int mask, int size, int seed)
    {
        Img o = new Img(size, size);
        float e = 1f / size;
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float u = (x + 0.5f) / size, v = (y + 0.5f) / size;
                float f = Field(mask, u, v, seed);
                float gx = (Field(mask, u + e, v, seed) - Field(mask, u - e, v, seed)) * 0.5f;
                float gy = (Field(mask, u, v + e, seed) - Field(mask, u, v - e, seed)) * 0.5f;
                float g = (float)Math.Sqrt(gx * gx + gy * gy);
                float dist = g > 1e-6f ? f / g : (f > 0 ? 999f : -999f); // signed pixel distance
                o.P[y * size + x] = Shade(dist, mask);
            }
        }
        return o;
    }

    static int Shade(float dist, int mask)
    {
        if (mask == 15 && dist > INNER_SHADE_PX) { return Img.Pack(1f, 1f, 1f, 1f); }
        float aa = Math.Min(1f, Math.Max(0f, dist + 0.5f));
        float ink = Sm(Math.Min(1f, Math.Max(0f, (dist - INK_PX + 1.5f) / 1.5f)));
        float shade = INNER_SHADE + (1f - INNER_SHADE) * Sm(Math.Min(1f, Math.Max(0f, dist / INNER_SHADE_PX)));
        float c = (INK_VALUE + (1f - INK_VALUE) * ink) * shade;
        float sa = dist < 0 ? SHADOW_ALPHA * (1f - Sm(Math.Min(1f, -dist / SHADOW_PX))) : SHADOW_ALPHA;
        float a = aa + (1f - aa) * sa;
        float rgb = a > 1e-4f ? (aa * c) / a : 0f;
        return Img.Pack(a, rgb, rgb, rgb);
    }

    // ---------- preview ----------
    static int Level(int x, int y, int levels, int seed)
    {
        float n = VNoise(x / 9f, y / 9f, 64, seed) * 0.75f + VNoise(x / 4f, y / 4f, 64, seed + 5) * 0.25f;
        return Math.Max(0, Math.Min(levels - 1, (int)(n * levels * 1.1f - 0.05f * levels)));
    }

    // texs[0] = base. masks[16]. px = output pixels per tile. world tiling: 1 texture = 4 tiles.
    public static Img Preview(Img[] texs, Img[] masks, int w, int h, int px, int seed)
    {
        Img o = new Img(w * px, h * px);
        int levels = texs.Length;
        int[,] lv = new int[w + 1, h + 1];
        for (int y = 0; y <= h; y++) for (int x = 0; x <= w; x++) lv[x, y] = Level(x, y, levels, seed);
        int ms = masks[15].W;
        for (int py = 0; py < o.H; py++)
        {
            for (int pxl = 0; pxl < o.W; pxl++)
            {
                int cx = pxl / px, cy = py / px;
                int mx = (pxl % px) * ms / px, my = (py % px) * ms / px;
                float wu = pxl / (float)(px * 4), wv = py / (float)(px * 4);
                float r = 0, g = 0, b = 0;
                for (int k = 0; k < levels; k++)
                {
                    int m = (lv[cx, cy] >= k ? 1 : 0) | (lv[cx + 1, cy] >= k ? 2 : 0)
                        | (lv[cx, cy + 1] >= k ? 4 : 0) | (lv[cx + 1, cy + 1] >= k ? 8 : 0);
                    if (k == 0) m = 15;
                    if (m == 0) continue;
                    Img t = texs[k];
                    int ti = ((int)(wv * t.H) % t.H) * t.W + ((int)(wu * t.W) % t.W);
                    int mi = my * ms + mx;
                    float a = masks[m].A(mi), mul = masks[m].R(mi);
                    r = r + (t.R(ti) * mul - r) * a; g = g + (t.G(ti) * mul - g) * a; b = b + (t.B(ti) * mul - b) * a;
                }
                o.P[py * o.W + pxl] = Img.Pack(1f, r, g, b);
            }
        }
        return o;
    }
}
'@
Add-Type -TypeDefinition $code -ReferencedAssemblies System.Drawing

function Save-Img($img, $path) { $b = $img.ToBitmap(); $b.Save($path, [System.Drawing.Imaging.ImageFormat]::Png); $b.Dispose() }
function Resize-Bitmap($src, $size) {
    $dst = New-Object System.Drawing.Bitmap $size, $size
    $g = [System.Drawing.Graphics]::FromImage($dst)
    $g.InterpolationMode = [System.Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
    $g.PixelOffsetMode = [System.Drawing.Drawing2D.PixelOffsetMode]::HighQuality
    $g.DrawImage($src, 0, 0, $size, $size); $g.Dispose(); return $dst
}

New-Item -ItemType Directory -Force -Path $OutTex, $OutMask, $PreviewDir | Out-Null
$SEED = 41

$texImgs = @()
foreach ($pair in $Textures.Split(',')) {
    $kv = $pair.Split('=')
    $src = [System.Drawing.Bitmap]::FromFile((Resolve-Path $kv[1]).Path)
    $rs = Resize-Bitmap $src $TexSize; $src.Dispose()
    $img = [Img]::FromBitmap($rs); $rs.Dispose()
    $seam = [Terrain]::Seamless($img, [int]($TexSize * 0.16))
    Save-Img $seam (Join-Path $OutTex ('ground_' + $kv[0] + '.png'))
    $texImgs += ,$seam
    Write-Output "texture $($kv[0]) done"
}

$masks = New-Object 'Img[]' 16
for ($m = 1; $m -lt 16; $m++) {
    $masks[$m] = [Terrain]::Mask($m, $MaskSize, $SEED)
    Save-Img $masks[$m] (Join-Path $OutMask ('edge_mask_{0:D2}.png' -f $m))
}
$masks[0] = New-Object Img $MaskSize, $MaskSize
Write-Output 'masks done'

$preview = [Terrain]::Preview([Img[]]$texImgs, $masks, 14, 9, 128, 7)
Save-Img $preview (Join-Path $PreviewDir 'DS_terrain_preview.png')
Write-Output 'preview done'
