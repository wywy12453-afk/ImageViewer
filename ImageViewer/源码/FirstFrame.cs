using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Threading.Tasks;

partial class Viewer {
    // Scale the decoded original once, off the UI thread. Pixel centres are
    // aligned to the target rectangle. PArgb remains premultiplied throughout.
    static unsafe Bitmap ScaleFirst(Bitmap src,int width,int height){
        if(width==src.Width&&height==src.Height)return src;
        int sw=src.Width,sh=src.Height;
        if(width<1||height<1||sw<2||sh<2||width>16384||height>16384||
            (long)width*height>34000000)return src;
        int[] offsets=new int[width],fractions=new int[width];
        for(int x=0;x<width;x++){
            double p=Math.Max(0,Math.Min(sw-1,(x+.5)*sw/width-.5));
            offsets[x]=Math.Min(sw-2,(int)p);
            fractions[x]=(int)((p-offsets[x])*256+.5);
        }
        var target=new Bitmap(width,height,PixelFormat.Format32bppPArgb);
        try{
            var input=src.LockBits(new Rectangle(0,0,sw,sh),ImageLockMode.ReadOnly,src.PixelFormat);
            try{
                var output=target.LockBits(new Rectangle(0,0,width,height),ImageLockMode.WriteOnly,target.PixelFormat);
                try{
                    Parallel.For(0,(height+31)/32,new ParallelOptions{MaxDegreeOfParallelism=6},block=>{
                        for(int y=block*32;y<Math.Min(height,block*32+32);y++){
                            double p=Math.Max(0,Math.Min(sh-1,(y+.5)*sh/height-.5));
                            int top=Math.Min(sh-2,(int)p);
                            uint v=(uint)((p-top)*256+.5),u=256-v;
                            uint* a=(uint*)((byte*)input.Scan0+input.Stride*top);
                            uint* b=(uint*)((byte*)input.Scan0+input.Stride*(top+1));
                            uint* d=(uint*)((byte*)output.Scan0+output.Stride*y);
                            const uint mask=0x00ff00ff;
                            for(int x=0;x<width;x++){
                                int i=offsets[x];
                                uint t=(uint)fractions[x],s=256-t;
                                uint tl=a[i],tr=a[i+1],bl=b[i],br=b[i+1];
                                uint ar=(((tl&mask)*s+(tr&mask)*t)>>8)&mask;
                                uint brb=(((bl&mask)*s+(br&mask)*t)>>8)&mask;
                                uint ag=((((tl>>8)&mask)*s+((tr>>8)&mask)*t)>>8)&mask;
                                uint bg=((((bl>>8)&mask)*s+((br>>8)&mask)*t)>>8)&mask;
                                d[x]=(((ar*u+brb*v)>>8)&mask)|((ag*u+bg*v)&0xff00ff00);
                            }
                        }
                    });
                }finally{target.UnlockBits(output);}
            }finally{src.UnlockBits(input);}
        }catch{target.Dispose();throw;}
        return target;
    }
    static Bitmap ReadyFrame(string file,Size size,float dpi){
        var src=(Bitmap)Read(file,false);
        double k=Math.Min((size.Width-20*dpi)/src.Width,(size.Height-104*dpi)/src.Height);
        try{
            var frame=ScaleFirst(src,(int)Math.Round(src.Width*k),(int)Math.Round(src.Height*k));
            if(frame!=src)src.Dispose();
            return frame;
        }catch{return src;}
    }
}
