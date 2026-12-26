using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media.Imaging;
using Microsoft.UI.Windowing;
using Microsoft.Win32.SafeHandles;
using System.IO.Pipes;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.WindowsRuntime;
using System.Text;
using WinRT.Interop;
using WinRT;
using Microsoft.UI.Composition;
using Microsoft.UI.Composition.SystemBackdrops;
using Windows.Graphics;

namespace GameNoticesUI;

internal record Frame(int X,int Y,int Width,int Scale,int Maximum,int Inset,int Lifetime,int Flags,int Side,long Target,
    string App,string Title,string Text,byte[] Pixels,long Received);

public partial class NoticeApp : Application
{
    private NoticeStack? flyout;
    public NoticeApp() { InitializeComponent(); }
    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        var argv=Environment.GetCommandLineArgs();
        if(argv.Length!=3 || !long.TryParse(argv[1],out var input) || !long.TryParse(argv[2],out var ready)) { Exit();return; }
        try{flyout=new NoticeStack();}
        catch{Exit();return;}
        var queue=Microsoft.UI.Dispatching.DispatcherQueue.GetForCurrentThread();
        _=Task.Run(() =>
        {
            try {
                // Unnamed, inherited handles to the shell add-on. Neither payloads nor credentials go in arguments.
                using var pipe=new AnonymousPipeClientStream(PipeDirection.In,new SafePipeHandle((nint)input,true));
                using var signal=new EventWaitHandle(false,EventResetMode.ManualReset);
                signal.SafeWaitHandle=new SafeWaitHandle((nint)ready,true);
                using var r=new BinaryReader(pipe,Encoding.Unicode);
                signal.Set();
                string Field() {
                    int size=r.ReadInt32();
                    if(size<0 || size>16384)throw new IOException();
                    var data=r.ReadBytes(size);if(data.Length!=size)throw new EndOfStreamException();
                    return Encoding.Unicode.GetString(data);
                }
                while(true){
                    int kind=r.ReadInt32();
                    if(kind==0){queue.TryEnqueue(()=>flyout.Dismiss());continue;}
                    if(kind!=1 && kind!=2)break;
                    int left=r.ReadInt32(),top=r.ReadInt32(),width=r.ReadInt32(),scale=r.ReadInt32();
                    int maximum=r.ReadInt32(),inset=r.ReadInt32(),lifetime=r.ReadInt32(),flags=r.ReadInt32(),last=r.ReadInt32();
                    int side=kind==2?last:40;
                    long target=kind==2?r.ReadInt64():(long)NoticeStack.Foreground();
                    if(side<16 || side>96 || width<160 || scale<500 || scale>6000)break;
                    var f=new Frame(left,top,width,scale,maximum,inset,lifetime,flags,side,target,
                        Field(),Field(),Field(),r.ReadBytes(side*side*4),Environment.TickCount64);
                    if(f.Pixels.Length!=side*side*4)break;
                    queue.TryEnqueue(()=>{try{flyout.Present(f);}catch{flyout.Close();Exit();}});
                }
            } catch(IOException) { }
              catch(ArgumentException) { }
            finally { queue.TryEnqueue(()=>{flyout.Close();Exit();}); }
        });
    }
}

internal sealed class NoticeStack
{
    [DllImport("user32.dll",EntryPoint="GetForegroundWindow")] internal static extern nint Foreground();
    private const int Slots=3;
    private readonly FlyoutWindow[] pool={new(),new(),new()};
    private readonly List<FlyoutWindow> rows=new(Slots);
    private readonly Queue<Frame> pending=new();
    private readonly DispatcherTimer timer=new();
    private long admitAt;
    private nint target;
    private bool closed;

    internal NoticeStack() {
        timer.Tick+=(_,_)=>{try{Step();}catch{Dismiss();}};
    }
    internal void Present(Frame f){
        if(closed)return;
        if(f.Target==0 || (nint)f.Target!=Foreground()){Dismiss();return;}
        if(target!=(nint)f.Target){Dismiss();target=(nint)f.Target;}
        // Only the newest few seconds of a huge burst are relevant to a game.
        while(pending.Count>=9)pending.Dequeue();
        pending.Enqueue(f);
        Step();
    }
    private void Step(){
        timer.Stop();
        if(closed || target==0 || target!=Foreground()){Dismiss();return;}
        long now=Environment.TickCount64;
        bool removed=false;
        for(int i=rows.Count-1;i>=0;i--){
            if(now<rows[i].End)continue;
            rows[i].Dismiss();rows.RemoveAt(i);removed=true;
        }
        if(removed){
            int offset=0;
            foreach(var row in rows){row.Reflow(now,offset);offset+=row.StepHeight;}
            admitAt=now+(rows.Count!=0 && rows[0].Smooth?215:0);
        }
        while(pending.TryPeek(out var next) && now-next.Received>Math.Clamp(3*next.Lifetime,6000,12000))
            pending.Dequeue();
        if(rows.Count<Slots && pending.Count>0 && now>=admitAt){
            var f=pending.Dequeue();
            var nextRow=pool.First(row=>!rows.Contains(row));
            if(target!=Foreground()){Dismiss();return;}
            if(nextRow.Present(f,rows.Sum(row=>row.StepHeight),now)){
                rows.Add(nextRow);
                admitAt=now+(nextRow.Smooth?95:0);
            }
        }
        int delay=90;
        foreach(var row in rows)delay=Math.Min(delay,row.Update(now));
        if(rows.Count<Slots && pending.Count!=0)
            delay=Math.Min(delay,(int)Math.Clamp(admitAt-now,1,90));
        if(rows.Count==0 && pending.Count==0)return;
        timer.Interval=TimeSpan.FromMilliseconds(Math.Max(8,delay));
        timer.Start();
    }
    internal void Dismiss(){
        timer.Stop();pending.Clear();
        foreach(var row in pool)row.Dismiss();
        rows.Clear();target=0;admitAt=0;
    }
    internal void Close(){
        if(closed)return;
        closed=true;Dismiss();
        foreach(var row in pool)row.Close();
    }
}

public sealed partial class FlyoutWindow : Window
{
    const int GWL_EXSTYLE=-20;
    const int PopupStyle=0x08000000|0x00080000|0x00000080|0x20;
    [DllImport("user32.dll", EntryPoint="GetWindowLongW")] private static extern int GetLong(nint h,int i);
    [DllImport("user32.dll", EntryPoint="SetWindowLongW")] private static extern int SetLong(nint h,int i,int v);
    [DllImport("user32.dll")] private static extern bool SetLayeredWindowAttributes(nint h,uint color,byte alpha,uint flags);
    [DllImport("user32.dll")] private static extern nint GetForegroundWindow();
    [DllImport("dwmapi.dll")] private static extern int DwmSetWindowAttribute(nint h,int key,ref int value,int bytes);
    [DllImport("user32.dll")] private static extern bool ShowWindow(nint h,int command);
    [DllImport("user32.dll",SetLastError=true)] private static extern bool SetWindowPos(nint h,nint after,int x,int y,int cx,int cy,uint flags);
    // WinUI's presenter enforces WS_DLGFRAME. Let the client fill the HWND,
    // avoiding the three-pixel classic raised frame on layered windows.
    private delegate nint WindowFilter(nint hwnd,uint msg,nuint w,nint l,nuint key,nuint data);
    [DllImport("comctl32.dll")] static extern bool SetWindowSubclass(nint h,WindowFilter proc,nuint id,nuint data);
    [DllImport("comctl32.dll")] static extern bool RemoveWindowSubclass(nint h,WindowFilter proc,nuint id);
    [DllImport("comctl32.dll")] static extern nint DefSubclassProc(nint h,uint msg,nuint w,nint l);
    private static readonly WindowFilter filter=FullClient;
    private static nint FullClient(nint hwnd,uint msg,nuint w,nint l,nuint key,nuint data){
        if(msg==0x0083 || msg==0x0085)return 0; // WM_NCCALCSIZE and WM_NCPAINT
        if(msg==0x0086)return 1;                // WM_NCACTIVATE
        if(msg==0x0082)RemoveWindowSubclass(hwnd,filter,key);
        return DefSubclassProc(hwnd,msg,w,l);
    }
    private readonly nint hwnd;
    private long begin;
    private long moveFrom;
    internal long End {get;private set;}
    internal bool Smooth {get;private set;}
    private int x,y,startY,endY,top;
    internal int StepHeight {get;private set;}
    private int opacity=-1;
    private bool running;
    private DesktopAcrylicController? acrylic;
    private readonly SystemBackdropConfiguration material=new(){IsInputActive=true};
    public FlyoutWindow(){
        InitializeComponent();
        hwnd=WindowNative.GetWindowHandle(this);
        var p=OverlappedPresenter.Create();
        p.IsResizable=false;
        p.IsMaximizable=false;
        p.IsMinimizable=false;
        p.SetBorderAndTitleBar(false,false);
        p.IsAlwaysOnTop=true;
        AppWindow.SetPresenter(p);
        AppWindow.IsShownInSwitchers=false;
        SetWindowSubclass(hwnd,filter,1,0);
        // A layered WinUI overlapped window can retain the classic 3D window edge.
        // Remove non-client chrome entirely so DWM applies just one rounded outline.
        int style=GetLong(hwnd,-16);
        SetLong(hwnd,-16,(style & ~0x00cf0000) | unchecked((int)0x80000000));
        SetLong(hwnd,GWL_EXSTYLE,(GetLong(hwnd,GWL_EXSTYLE)|PopupStyle|8)&~0x60301);
        SetWindowPos(hwnd,0,0,0,0,0,0x0237);
        try {
            if(DesktopAcrylicController.IsSupported()){
                acrylic=new DesktopAcrylicController{Kind=DesktopAcrylicKind.Base};
                if(!acrylic.AddSystemBackdropTarget(this.As<ICompositionSupportsSystemBackdrop>())) {
                    acrylic.Dispose();acrylic=null;
                }else acrylic.SetSystemBackdropConfiguration(material);
            }
        }catch {acrylic?.Dispose();acrylic=null;}
        if(acrylic==null)SystemBackdrop=new Microsoft.UI.Xaml.Media.DesktopAcrylicBackdrop();
        Closed+=(_,_)=>acrylic?.Dispose();
        int rounded=2;DwmSetWindowAttribute(hwnd,33,ref rounded,4);
        int off=1;DwmSetWindowAttribute(hwnd,3,ref off,4);
        // Single system-drawn radius, without a second contrasting outline.
        int noOutline=unchecked((int)0xfffffffe);
        DwmSetWindowAttribute(hwnd,34,ref noOutline,4);
    }
    internal bool Present(Frame f,int offset,long now){
        if((GetLong(hwnd,GWL_EXSTYLE)&PopupStyle)!=PopupStyle)return false;
        int max=Math.Clamp(f.Maximum,280,880);
        if((nint)f.Target!=GetForegroundWindow())return false;
        bool secret=(f.Flags&1)!=0;
        Smooth=(f.Flags&2)!=0;
        Root.RequestedTheme=(f.Flags&4)!=0?ElementTheme.Light:ElementTheme.Dark;
        material.Theme=(f.Flags&4)!=0?SystemBackdropTheme.Light:SystemBackdropTheme.Dark;
        if(acrylic!=null){
            bool light=material.Theme==SystemBackdropTheme.Light;
            acrylic.TintColor=light?Windows.UI.Color.FromArgb(255,249,249,249):Windows.UI.Color.FromArgb(255,29,29,29);
            acrylic.FallbackColor=light?Windows.UI.Color.FromArgb(255,247,247,247):Windows.UI.Color.FromArgb(255,40,40,40);
            acrylic.LuminosityOpacity=light?0.83f:0.80f;
            acrylic.TintOpacity=0.62f;
        }
        Shield.Visibility=secret?Visibility.Visible:Visibility.Collapsed;
        SourceName.Text=f.App;Headline.Text=f.Title;Detail.Text=f.Text;
        Detail.Visibility=f.Text.Length==0?Visibility.Collapsed:Visibility.Visible;

        bool icon=f.Pixels.Any(v=>v!=0);
        Logo.Source=null;
        if(icon){
            var bmp=new WriteableBitmap(f.Side,f.Side);
            using(var buffer=bmp.PixelBuffer.AsStream())buffer.Write(f.Pixels);
            bmp.Invalidate();
            Logo.Source=bmp;
        }
        DefaultIcon.Visibility=icon?Visibility.Collapsed:Visibility.Visible;
        DefaultIcon.Glyph=f.App.Contains("Outlook")||f.App.Contains("邮件")?"\uE715":f.App.Contains("QQ")||f.App.Contains("Telegram")?"\uE8BD":"\uEA8F";
        double scale=Math.Clamp(f.Scale/1000.0,0.75,5.0);
        Rule.Width=1/scale;

        // Measure unconstrained after resetting the recycled row. If it would
        // cross the cap, balance two lines instead of leaving an orphaned word.
        bool hasBody=f.Text.Length!=0;
        double cap=Math.Min(max,Math.Max(192,f.Width/scale-32));
        SourceName.MaxWidth=Math.Clamp(cap*.18,52,100);
        Headline.MaxWidth=hasBody?Math.Clamp(cap*.26,64,146):double.PositiveInfinity;
        Detail.MaxWidth=double.PositiveInfinity;
        Headline.MaxLines=Detail.MaxLines=1;
        Headline.TextWrapping=Detail.TextWrapping=TextWrapping.NoWrap;
        Root.InvalidateMeasure();
        Root.Measure(new Windows.Foundation.Size(double.PositiveInfinity,double.PositiveInfinity));
        double ideal=Math.Ceiling(Root.DesiredSize.Width)+2;
        double dip=Math.Clamp(ideal,100,cap);
        if(ideal>cap){
            var primary=hasBody?Detail:Headline;
            double fixedWidth=ideal-primary.DesiredSize.Width;
            dip=Math.Min(cap,Math.Max(cap*.76,Math.Ceiling(fixedWidth+primary.DesiredSize.Width*.57+6)));
            primary.MaxLines=2;
            primary.TextWrapping=TextWrapping.Wrap;
            if(!hasBody)primary.MaxWidth=Math.Max(40,dip-fixedWidth);
        }
        Root.InvalidateMeasure();
        Root.Measure(new Windows.Foundation.Size(dip,double.PositiveInfinity));
        double neededHeight=Math.Max(40,Math.Ceiling(Root.DesiredSize.Height)+16);
        int width=Math.Min(f.Width-12,(int)Math.Ceiling(dip*scale));
        int height=(int)Math.Ceiling(neededHeight*scale);
        if(width<100 || (nint)f.Target!=GetForegroundWindow())return false;
        x=f.X+(f.Width-width)/2;
        top=f.Y+(int)Math.Round(f.Inset*scale);
        StepHeight=height+(int)Math.Round(6*scale);
        endY=top+offset;
        y=startY=endY+(Smooth?(int)Math.Round(6*scale):0);
        begin=moveFrom=now;
        End=begin+Math.Clamp(f.Lifetime,500,10000);
        AppWindow.MoveAndResize(new RectInt32(x,y,width,height));
        opacity=Smooth?1:255;
        SetLayeredWindowAttributes(hwnd,0,(byte)opacity,2);
        AppWindow.Show(false);
        // The presenter reapplies WS_DLGFRAME on first Show even for borderless windows.
        SetLong(hwnd,-16,GetLong(hwnd,-16)&~0x00cf0000);
        SetLong(hwnd,GWL_EXSTYLE,(GetLong(hwnd,GWL_EXSTYLE)|PopupStyle|8)&~0x60301);
        SetWindowPos(hwnd,(nint)(-1),0,0,0,0,0x0273);
        running=true;
        return true;
    }
    internal void Reflow(long now,int offset){
        int to=top+offset;
        if(endY==to)return;
        startY=y;endY=to;moveFrom=now;
    }
    internal int Update(long now){
        if(!running)return 90;
        var remaining=End-now;
        var elapsed=now-begin;
        bool movingRow=moveFrom>begin;
        double progress=Smooth?Math.Clamp((now-moveFrom)/(movingRow?210.0:160.0),0,1):1;
        double ease=movingRow?progress*progress*(3-2*progress):1-Math.Pow(1-progress,3);
        int toY=(int)Math.Round(startY+(endY-startY)*ease);
        if(y!=toY || (GetLong(hwnd,GWL_EXSTYLE)&8)==0){
            y=toY;
            SetWindowPos(hwnd,(nint)(-1),x,y,0,0,0x0211);
        }
        double fade=Smooth?Math.Clamp(Math.Min(elapsed/145.0,remaining/180.0),0,1):1;
        int alpha=Math.Max(1,(int)Math.Round(fade*255));
        if(opacity!=alpha){
            opacity=alpha;
            SetLayeredWindowAttributes(hwnd,0,(byte)alpha,2);
        }
        if(progress<1 || fade<1)return 12;
        return (int)Math.Clamp(remaining-(Smooth?180:0),10,90);
    }
    internal void Dismiss(){
        if(running){ShowWindow(hwnd,0);running=false;}
        SourceName.Text=Headline.Text=Detail.Text=string.Empty;
        Logo.Source=null;
    }
}
