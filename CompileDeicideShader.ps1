$ErrorActionPreference = "Stop"

$fxPath = Join-Path (Get-Location) "Content\Effects\DeicideDeathBeam.fx"
$outPath = Join-Path (Get-Location) "Content\Effects\DeicideDeathBeam.fxb"

if (-not (Test-Path $fxPath)) {
    Write-Error "Cannot find $fxPath — run this script from the helluvia01 root directory!"
    exit 1
}

Add-Type -TypeDefinition @"
using System;
using System.IO;
using System.Runtime.InteropServices;

public static class HelluviaFxCompiler
{
    [DllImport("d3dcompiler_47.dll", CallingConvention = CallingConvention.StdCall)]
    private static extern int D3DCompileFromFile(
        [MarshalAs(UnmanagedType.LPWStr)] string pFileName,
        IntPtr pDefines,
        IntPtr pInclude,
        [MarshalAs(UnmanagedType.LPStr)] string pEntrypoint,
        [MarshalAs(UnmanagedType.LPStr)] string pTarget,
        uint Flags1,
        uint Flags2,
        out IntPtr ppCode,
        out IntPtr ppErrorMsgs
    );

    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    private delegate IntPtr GetBufferPointerDelegate(IntPtr blob);

    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    private delegate UIntPtr GetBufferSizeDelegate(IntPtr blob);

    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    private delegate uint ReleaseDelegate(IntPtr obj);

    private static byte[] ReadBlob(IntPtr blob)
    {
        IntPtr vtable = Marshal.ReadIntPtr(blob);
        var getPtr = Marshal.GetDelegateForFunctionPointer<GetBufferPointerDelegate>(Marshal.ReadIntPtr(vtable, 3 * IntPtr.Size));
        var getSize = Marshal.GetDelegateForFunctionPointer<GetBufferSizeDelegate>(Marshal.ReadIntPtr(vtable, 4 * IntPtr.Size));
        IntPtr ptr = getPtr(blob);
        int size = checked((int)getSize(blob).ToUInt64());
        byte[] data = new byte[size];
        Marshal.Copy(ptr, data, 0, size);
        return data;
    }

    private static void ReleaseBlob(IntPtr blob)
    {
        if (blob == IntPtr.Zero) return;
        IntPtr vtable = Marshal.ReadIntPtr(blob);
        var rel = Marshal.GetDelegateForFunctionPointer<ReleaseDelegate>(Marshal.ReadIntPtr(vtable, 2 * IntPtr.Size));
        rel(blob);
    }

    public static void CompileFx20(string fxFile, string outFxbFile)
    {
        IntPtr code, err;
        int hr = D3DCompileFromFile(fxFile, IntPtr.Zero, (IntPtr)1, null, "fx_2_0", 0, 0, out code, out err);
        string errText = err != IntPtr.Zero ? System.Text.Encoding.ASCII.GetString(ReadBlob(err)) : "";
        ReleaseBlob(err);
        if (hr < 0 || code == IntPtr.Zero)
        {
            ReleaseBlob(code);
            throw new Exception("D3DCompileFromFile failed (0x" + hr.ToString("X8") + "):\n" + errText);
        }
        try
        {
            byte[] bytes = ReadBlob(code);
            File.WriteAllBytes(outFxbFile, bytes);
        }
        finally
        {
            ReleaseBlob(code);
        }
    }
}
"@

[HelluviaFxCompiler]::CompileFx20($fxPath, $outPath)
$len = (Get-Item $outPath).Length
Write-Host "[OK] Compiled DeicideDeathBeam.fxb ($len bytes)!" -ForegroundColor Green
