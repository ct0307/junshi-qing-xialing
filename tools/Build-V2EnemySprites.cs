// 编译：csc /optimize+ /r:System.Drawing.dll tools/Build-V2EnemySprites.cs
// 参数为已按敌军 ID 归档的深松墨底原图目录、新建的资源目录。只写新文件。
using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Drawing.Drawing2D;
using System.IO;
using System.Runtime.InteropServices;

internal static class BuildV2EnemySprites
{
    private static void Main(string[] args)
    {
        string[] sources = Directory.GetFiles(args[0], "*.jpg");
        if (sources.Length != 21 || Directory.Exists(args[1])) throw new IOException("需 21 份原图和未使用的输出路径");
        Directory.CreateDirectory(args[1]);
        foreach (string file in sources)
            using (var src = new Bitmap(file))
                Import(src, Path.Combine(args[1], Path.GetFileNameWithoutExtension(file) + ".png"));
    }

    private static void Import(Bitmap src, string path)
    {
        int n = src.Width;
        if (n != 2048 || src.Height != n) throw new InvalidDataException(path);
        var rect = new Rectangle(0, 0, n, n);
        var bits = src.LockBits(rect, ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
        var pixels = new byte[n*n*4];
        Marshal.Copy(bits.Scan0, pixels, 0, pixels.Length);
        src.UnlockBits(bits);
        // 按四角估计色键。识别负空间内的松墨色，保留暗甲、黑色线稿与弓弦。
        int r = 0, g = 0, b = 0;
        for (int y = 0; y < n; y += n-32)
            for (int x = 0; x < n; x += n-32)
                for (int j = y; j < y+32; ++j)
                    for (int i = x; i < x+32; ++i)
                    {
                        int k = (n*j+i)*4;
                        b += pixels[k]; g += pixels[k+1]; r += pixels[k+2];
                    }
        r /= 4096; g /= 4096; b /= 4096;
        if (g-r < 6 || b-r < 6) throw new InvalidDataException("底色异常 " + path);
        int l=n, t=n, right=0, bottom=0;
        var rows = new int[n];
        var cols = new int[n];
        // 背景在亮色兵刃旁有低亮度渐变，仅沿连通的底色消除，避免误伤内部铁甲。
        var bg = new bool[n*n];
        var queue = new int[n*n];
        int tail=0;
        for (int i=0;i<n*n;i++)
        {
            int k=i*4;
            if (Math.Abs(pixels[k]-b)<=5 && Math.Abs(pixels[k+1]-g)<=5 && Math.Abs(pixels[k+2]-r)<=5)
            {
                bg[i]=true;
                queue[tail++]=i;
            }
        }
        int[] strides = {1,-1,n,-n};
        for (int j=0;j<tail;j++)
            foreach (int step in strides)
            {
                int i=queue[j]+step;
                if (i<0 || i>=n*n || bg[i]) continue;
                int k=i*4;
                if (pixels[k]>=21 && pixels[k]<=44 && pixels[k+1]>=26 && pixels[k+1]<=45 &&
                    pixels[k+2]<=46 && pixels[k+2]<=pixels[k+1]+7 &&
                    (pixels[k+1]-pixels[k+2]>=5 || pixels[k+1]-pixels[k]>=4))
                {
                    bg[i]=true;
                    queue[tail++]=i;
                }
            }
        for (int k=0; k<pixels.Length; k+=4)
        {
            if (bg[k/4]) { pixels[k+3]=0; continue; }
            int db=pixels[k]-b, dg=pixels[k+1]-g, dr=pixels[k+2]-r;
            int key = Math.Min(pixels[k],pixels[k+1])-pixels[k+2];
            int dist = db*db + dg*dg + dr*dr;
            double a = Math.Max((Math.Sqrt(dist)-10)/14, (10-key)/8.0);
            a = Math.Min(1, Math.Max(0,a));
            pixels[k+3]=(byte)Math.Round(255*a);
            if (a <= 0) continue;
            if (a < 1)
            {
                // 半透明轮廓扣除底色贡献，减小缩小后出现的青边。
                pixels[k] = Unmix(pixels[k],b,a);
                pixels[k+1] = Unmix(pixels[k+1],g,a);
                pixels[k+2] = Unmix(pixels[k+2],r,a);
            }
            if (a < 0.7) continue;
            int x=k/4%n, y=k/4/n;
            rows[y]++; cols[x]++;
        }
        l=Array.FindIndex(cols, v=>v>10);
        t=Array.FindIndex(rows, v=>v>10);
        right=Array.FindLastIndex(cols, v=>v>10);
        bottom=Array.FindLastIndex(rows, v=>v>10);
        Console.WriteLine("{0} key={1},{2},{3} bounds={4},{5},{6},{7}",path,r,g,b,l,t,right,bottom);
        int w=right-l+1,h=bottom-t+1;
        if (w<400 || h<1000 || l<5 || t<5 || right>=n-5 || bottom>=n-5)
            throw new InvalidDataException("轮廓越界 " + path + " " + l + "," + t + "," + right + "," + bottom);
        using(var layer=new Bitmap(n,n,PixelFormat.Format32bppArgb))
        using(var sprite=new Bitmap(768,768,PixelFormat.Format32bppArgb))
        {
            bits=layer.LockBits(rect,ImageLockMode.WriteOnly,PixelFormat.Format32bppArgb);
            Marshal.Copy(pixels,0,bits.Scan0,pixels.Length);
            layer.UnlockBits(bits);
            float scale=Math.Min(710f/w,660f/h);
            using(var gfx=Graphics.FromImage(sprite))
            {
                gfx.InterpolationMode=InterpolationMode.HighQualityBicubic;
                gfx.PixelOffsetMode=PixelOffsetMode.HighQuality;
                gfx.DrawImage(layer,384-(l+w*.5f)*scale,699-(bottom+1)*scale,n*scale,n*scale);
            }
            sprite.Save(path,ImageFormat.Png);
            Console.WriteLine("{0} {1}x{2} bg {3},{4},{5}",Path.GetFileName(path),w,h,r,g,b);
        }
    }
    private static byte Unmix(byte v,int key,double alpha)
    {
        return (byte)Math.Max(0,Math.Min(255,key+(v-key)/Math.Max(.45,alpha)));
    }
}
