using OpenHub.Core;
using System.IO;
using System.IO.Compression;
using System.Runtime.InteropServices;
using System.Security.Cryptography.X509Certificates;

namespace OpenHub.App;

static class VerifiedUpdater
{
    [StructLayout(LayoutKind.Sequential)]
    struct FileInfoNative { public uint Size; public nint Path,Handle,Subject; }
    [StructLayout(LayoutKind.Sequential)]
    struct Trust
    {
        public uint Size;
        public nint Policy,Sip;
        public uint Ui,Revocation,Choice;
        public nint File;
        public uint Action;
        public nint State,Url;
        public uint Flags,Context;
        public nint Signature;
    }
    [DllImport("wintrust.dll",ExactSpelling=true)]
    static extern int WinVerifyTrust(nint window,ref Guid action,ref Trust data);

    public static void Validate(string exe)
    {
        using var locked=new FileStream(exe,FileMode.Open,FileAccess.Read,FileShare.Read);
        var action=new Guid("00AAC56B-CD44-11D0-8CC2-00C04FC295EE");
        var file=new FileInfoNative { Size=(uint)Marshal.SizeOf<FileInfoNative>(),Path=Marshal.StringToCoTaskMemUni(exe) };
        var ptr=Marshal.AllocHGlobal((int)file.Size);
        try
        {
            Marshal.StructureToPtr(file,ptr,false);
            var trust=new Trust { Size=(uint)Marshal.SizeOf<Trust>(),Ui=2,Choice=1,File=ptr,Action=1,Flags=0x80 };
            try
            {
                if(WinVerifyTrust(-1,ref action,ref trust)!=0) throw new InvalidDataException("Windows could not verify the signature.");
            }
            finally { trust.Action=2; WinVerifyTrust(-1,ref action,ref trust); }
            // X509CertificateLoader cannot extract an embedded Authenticode certificate from a PE.
#pragma warning disable SYSLIB0057
            using var signer=X509Certificate.CreateFromSignedFile(exe);
#pragma warning restore SYSLIB0057
            using var cert=X509CertificateLoader.LoadCertificate(signer.GetRawCertData());
            if(cert.GetNameInfo(X509NameType.SimpleName,false)!="Logitech Inc") throw new InvalidDataException("Unexpected publisher.");
        }
        finally { Marshal.FreeHGlobal(ptr); Marshal.FreeCoTaskMem(file.Path); }
    }

    public static async Task<string> Prepare(string model,Package item,CancellationToken cancel)
    {
        var data=await FirmwareCatalog.Download(model,item,cancel);
        var dir=Directory.CreateTempSubdirectory("OpenHub-");
        try
        {
            string exe;
            if(model=="G560")
            {
                using var zip=new ZipArchive(new MemoryStream(data));
                zip.ExtractToDirectory(dir.FullName);
                exe=Directory.GetFiles(dir.FullName,"updater.exe",SearchOption.AllDirectories).Single();
            }
            else { exe=Path.Combine(dir.FullName,"update.exe"); await File.WriteAllBytesAsync(exe,data,cancel); }
            Validate(exe);
            return exe;
        }
        catch { dir.Delete(true); throw; }
    }
}
