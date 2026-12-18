using System.Runtime.InteropServices;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace OpenHub.App;

// Video-only DirectShow graph. Convert native YUY2 to WPF BGR24 at display time.
sealed class CameraPreview : IDisposable
{
    [StructLayout(LayoutKind.Sequential)]
    struct Media
    {
        public Guid Major, Sub;
        public int Fixed, Compressed, Size;
        public Guid Format;
        public IntPtr Unknown;
        public int Length;
        public IntPtr Data;
    }
    [ComImport,Guid("56A86895-0AD4-11CE-B03A-0020AF0BA770"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface BaseFilter {}
    [ComImport,Guid("56A868A9-0AD4-11CE-B03A-0020AF0BA770"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface Graph { void Add(BaseFilter filter,[MarshalAs(UnmanagedType.LPWStr)] string name); }

    [ComImport,Guid("93E5A4E0-2D50-11D2-ABFA-00A0C9C6E38D"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface Capture
    {
        void SetGraph(Graph graph);
        void GetGraph(); void OutputFile(); void Find();
        void Render(ref Guid pin,ref Guid type,[MarshalAs(UnmanagedType.IUnknown)]object source,
            BaseFilter transform,BaseFilter sink);
    }
    [ComImport,Guid("56A868B1-0AD4-11CE-B03A-0020AF0BA770"),InterfaceType(ComInterfaceType.InterfaceIsDual)]
    interface Playback { void Run(); void Pause(); void Stop(); }

    [ComImport,Guid("6B652FFF-11FE-4fce-92AD-0266B5D7C78F"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface Grab
    {
        void OneShot(int enabled);
        void SetType(ref Media type);
        void Connected(out Media type);
        void Buffer(int enabled);
        void Current();void Sample();
        void Callback(Receiver? callback,int method);
    }
    [ComVisible(true),Guid("0579154A-2B53-4994-B0D0-E773148EFF85"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface Receiver
    {
        [PreserveSig] int SampleCB(double time,IntPtr sample);
        [PreserveSig] int BufferCB(double time,IntPtr data,int size);
    }
    [ComVisible(true),ClassInterface(ClassInterfaceType.None)]
    public sealed class Frames : Receiver
    {
        public byte[] Pixels=[];
        public bool Ready;
        public int SampleCB(double time,IntPtr sample)=>0;
        public int BufferCB(double time,IntPtr data,int size)
        {
            lock(this){
                if(!Ready && size>=Pixels.Length && Pixels.Length>0){
                    Marshal.Copy(data,Pixels,0,Pixels.Length);
                    Ready=true;
                }
            }
            return 0;
        }
    }
    readonly List<object> objects=[];
    T Create<T>(string id)
    {
        var obj=Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid(id))!)!;
        objects.Add(obj);
        return (T)obj;
    }
    Playback? playback;
    Grab? grab;
    readonly Frames frames=new();
    long lastFrame;
    int stride,height;
    byte[] bgr=[];
    WriteableBitmap? bitmap;
    public CameraSettings Camera { get; }=new();

    public void Start()
    {
        var graph=Create<Graph>("E436EBB3-524F-11CE-9F53-0020AF0BA770");
        var builder=Create<Capture>("BF87B6E1-8C27-11D0-B3F0-00AA003761C5");
        builder.SetGraph(graph);
        grab=Create<Grab>("C1F400A0-3F08-11D3-9F0B-006008039E37");
        var sink=Create<BaseFilter>("C1F400A4-3F08-11D3-9F0B-006008039E37");
        graph.Add((BaseFilter)Camera.Source,"C920");
        graph.Add((BaseFilter)grab,"RGB");
        graph.Add(sink,"Preview");
        var video=new Media{Major=new("73646976-0000-0010-8000-00AA00389B71"),Sub=new("32595559-0000-0010-8000-00AA00389B71"),Format=new("05589F80-C356-11CE-BF01-00AA0055595A")};
        grab.SetType(ref video);
        grab.Buffer(0);
        Guid pin=new("FB6C4281-0353-11D1-905F-0000C0CC16BA");
        builder.Render(ref pin,ref video.Major,Camera.Source,(BaseFilter)grab,sink);
        grab.Connected(out var media);
        try{
            if(media.Format!=video.Format||media.Sub!=video.Sub||media.Length<88||media.Data==IntPtr.Zero)throw new NotSupportedException("Unsupported camera format.");
            int width=Marshal.ReadInt32(media.Data,52);
            height=Marshal.ReadInt32(media.Data,56);
            if(width is <1 or >4096 || height is <1 or >2160)throw new NotSupportedException("Unsupported frame size.");
            stride=width*3;
            if(width%2!=0)throw new NotSupportedException();
            bgr=new byte[stride*height];
            frames.Pixels=new byte[width*height*2];
            bitmap=new WriteableBitmap(width,height,96,96,PixelFormats.Bgr24,null);
        }finally{
            Marshal.FreeCoTaskMem(media.Data);
            if(media.Unknown!=IntPtr.Zero)Marshal.Release(media.Unknown);
        }
        grab.Callback(frames,1);
        playback=(Playback)graph;
        playback.Run();
    }

    public BitmapSource? Frame()
    {
        lock(frames){
            if(!frames.Ready){
                if(lastFrame>0 && Environment.TickCount64-lastFrame>4000)throw new TimeoutException("Camera disconnected.");
                return lastFrame==0?null:bitmap;
            }
            // YUY2 shares U and V between two neighboring pixels (limited range BT.601).
            var src=frames.Pixels;
            int dest=0;
            static byte Clip(int n)=>(byte)Math.Clamp((n+128)>>8,0,255);
            for(int i=0;i<src.Length;i+=4){
                int u=src[i+1]-128,v=src[i+3]-128;
                for(int j=0;j<=2;j+=2){
                    int y=298*(src[i+j]-16);
                    bgr[dest++]=Clip(y+516*u);
                    bgr[dest++]=Clip(y-100*u-208*v);
                    bgr[dest++]=Clip(y+409*v);
                }
            }
            bitmap!.WritePixels(new(0,0,bitmap.PixelWidth,height),bgr,stride,0);
            frames.Ready=false;
            lastFrame=Environment.TickCount64;
            return bitmap;
        }
    }

    public void Dispose()
    {
        try{playback?.Stop();}catch(COMException){}
        for(int i=objects.Count-1;i>=0;i--)Marshal.ReleaseComObject(objects[i]);
        objects.Clear();
        Camera.Dispose();
        lock(frames){Array.Clear(bgr);Array.Clear(frames.Pixels);frames.Pixels=[];}
    }
}
