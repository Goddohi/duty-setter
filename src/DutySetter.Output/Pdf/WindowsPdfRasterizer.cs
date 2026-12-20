using System.Runtime.InteropServices;
namespace DutySetter.Output.Pdf;

/// <summary>Windows.Data.Pdf ABI from the Windows SDK. No extra SDK, NuGet renderer or helper process.</summary>
public static class WindowsPdfRasterizer
{
    [UnmanagedFunctionPointer(CallingConvention.StdCall)]private delegate int Query(nint self,ref Guid iid,out nint value);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)]private delegate int Ptr(nint self,out nint value);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)]private delegate int ObjectArg(nint self,nint value,out nint result);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)]private delegate int ObjectsArg(nint self,nint first,nint second,out nint result);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)]private delegate int Uint(nint self,out uint value);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)]private delegate int PutUint(nint self,uint value);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)]private delegate int PutBool(nint self,byte value);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)]private delegate int Page(nint self,uint number,out nint value);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)]private delegate int SizeCall(nint self,out PdfSize size);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)]private delegate int Empty(nint self);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)]private delegate int Seek(nint self,long move,int origin,out long position);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)]private delegate int Read(nint self,nint buffer,uint count,out uint read);
    [StructLayout(LayoutKind.Sequential)]private struct PdfSize {public float Width;public float Height;}
    [DllImport("combase.dll",ExactSpelling=true)]private static extern int RoInitialize(uint kind);
    [DllImport("combase.dll",ExactSpelling=true)]private static extern void RoUninitialize();
    [DllImport("combase.dll",ExactSpelling=true,CharSet=CharSet.Unicode)]private static extern int WindowsCreateString(string value,uint length,out nint handle);
    [DllImport("combase.dll",ExactSpelling=true)]private static extern int WindowsDeleteString(nint handle);
    [DllImport("combase.dll",ExactSpelling=true)]private static extern int RoGetActivationFactory(nint name,ref Guid iid,out nint value);
    [DllImport("combase.dll",ExactSpelling=true)]private static extern int RoActivateInstance(nint name,out nint value);
    [DllImport("shlwapi.dll",ExactSpelling=true)]private static extern nint SHCreateMemStream(byte[]? value,uint size);
    [DllImport("shcore.dll",ExactSpelling=true)]private static extern int CreateRandomAccessStreamOverStream(nint stream,uint options,ref Guid iid,out nint random);
    private static readonly Guid RandomStream=new("905a0fe1-bc53-11df-8c49-001e4fc686da");
    private static T Method<T>(nint value,int slot) where T:Delegate=>Marshal.GetDelegateForFunctionPointer<T>(Marshal.ReadIntPtr(Marshal.ReadIntPtr(value),slot*IntPtr.Size));
    private static void Check(int result)=>Marshal.ThrowExceptionForHR(result);
    private static nint Interface(nint value,Guid iid){Check(Method<Query>(value,0)(value,ref iid,out var result));return result;}
    private static void Release(nint value){if(value!=0)Marshal.Release(value);}
    private static nint Activate(string name,Guid? iid=null)
    {
        Check(WindowsCreateString(name,(uint)name.Length,out var text));
        try{if(iid is { } id){Check(RoGetActivationFactory(text,ref id,out var factory));return factory;}Check(RoActivateInstance(text,out var value));return value;}
        finally{WindowsDeleteString(text);}
    }
    private static void Wait(nint operation,CancellationToken cancellation)
    {
        var info=Interface(operation,new("00000036-0000-0000-c000-000000000046"));
        try
        {
            while(true)
            {
                if(cancellation.IsCancellationRequested){Method<Empty>(info,9)(info);cancellation.ThrowIfCancellationRequested();}
                Check(Method<Uint>(info,7)(info,out var status));if(status==1)return;
                if(status==2)throw new OperationCanceledException(cancellation);
                if(status==3){Check(Method<Uint>(info,8)(info,out var error));Check(unchecked((int)error));throw new InvalidOperationException("PDF를 렌더링하지 못했습니다.");}
                Thread.Sleep(5);
            }
        }
        finally{Release(info);}
    }
    public static IReadOnlyList<PdfRasterPage> Render(byte[] bytes,double scale=1.5,CancellationToken cancellation=default)
    {
        if(bytes.Length==0||!double.IsFinite(scale)||scale is <.25 or >4)throw new ArgumentException("PDF 미리보기 입력을 확인해 주세요.");
        Check(RoInitialize(1));nint factory=0,input=0,random=0,operation=0,document=0;
        try
        {
            input=SHCreateMemStream(bytes,(uint)bytes.Length);if(input==0)throw new OutOfMemoryException();var iid=RandomStream;
            Check(CreateRandomAccessStreamOverStream(input,0,ref iid,out random));
            factory=Activate("Windows.Data.Pdf.PdfDocument",new("433a0b5f-c007-4788-90f2-08143d922599"));
            Check(Method<ObjectArg>(factory,8)(factory,random,out operation));Wait(operation,cancellation);Check(Method<Ptr>(operation,8)(operation,out document));
            Check(Method<Uint>(document,7)(document,out var count));if(count==0)throw new InvalidOperationException("PDF에 출력할 쪽이 없습니다.");
            var pages=new List<PdfRasterPage>();
            for(uint index=0;index<count;index++)
            {
                cancellation.ThrowIfCancellationRequested();nint page=0,optionsObject=0,options=0,output=0,outputRandom=0,render=0;
                try
                {
                    Check(Method<Page>(document,6)(document,index,out page));Check(Method<SizeCall>(page,10)(page,out var size));
                    int width=(int)Math.Ceiling(size.Width*scale),height=(int)Math.Ceiling(size.Height*scale);
                    optionsObject=Activate("Windows.Data.Pdf.PdfPageRenderOptions");options=Interface(optionsObject,new("3c98056f-b7cf-4c29-9a04-52d90267f425"));
                    Check(Method<PutUint>(options,9)(options,(uint)width));Check(Method<PutUint>(options,11)(options,(uint)height));
                    Check(Method<PutBool>(options,15)(options,1));
                    output=SHCreateMemStream(null,0);if(output==0)throw new OutOfMemoryException();Check(CreateRandomAccessStreamOverStream(output,0,ref iid,out outputRandom));
                    Check(Method<ObjectsArg>(page,7)(page,outputRandom,options,out render));Wait(render,cancellation);Check(Method<Empty>(render,8)(render));
                    Check(Method<Seek>(output,5)(output,0,2,out var length));if(length is <=0 or >64*1024*1024)throw new InvalidOperationException("PDF 미리보기 크기를 확인해 주세요.");
                    Check(Method<Seek>(output,5)(output,0,0,out _));var buffer=Marshal.AllocCoTaskMem((int)length);
                    try{Check(Method<Read>(output,3)(output,buffer,(uint)length,out var read));if(read!=length)throw new IOException("미리보기 이미지를 끝까지 읽지 못했습니다.");var png=new byte[read];Marshal.Copy(buffer,png,0,png.Length);pages.Add(new(png,width,height));}
                    finally{Marshal.FreeCoTaskMem(buffer);}
                }
                finally{Release(render);Release(outputRandom);Release(output);Release(options);Release(optionsObject);Release(page);}
            }
            return pages;
        }
        finally{Release(document);Release(operation);Release(random);Release(input);Release(factory);RoUninitialize();}
    }
}
