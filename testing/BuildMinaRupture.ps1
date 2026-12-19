$ErrorActionPreference = 'Stop'
$source = [IO.File]::ReadAllBytes((Join-Path $PSScriptRoot 'MinaRupture.fx'))
$output = Join-Path $PSScriptRoot '..\Content\Effects\MinaRupture.fxb'
if (-not ('MinaEffectCompiler' -as [type])) {
    Add-Type -TypeDefinition @'
using System;
using System.Runtime.InteropServices;
using System.Text;

public static class MinaEffectCompiler
{
    [ComImport, Guid("8BA5FB08-5195-40e2-AC58-0D989C3A0102"),
     InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IBlob
    {
        [PreserveSig] IntPtr GetBufferPointer();
        [PreserveSig] UIntPtr GetBufferSize();
    }

    [DllImport("d3dcompiler_47.dll", ExactSpelling = true, CharSet = CharSet.Ansi)]
    private static extern int D3DCompile(byte[] data, UIntPtr size, string name,
        IntPtr macros, IntPtr includes, string entry, string profile,
        uint flags, uint effectFlags, out IBlob code, out IBlob errors);

    private static byte[] Read(IBlob blob)
    {
        byte[] bytes = new byte[checked((int)blob.GetBufferSize().ToUInt64())];
        Marshal.Copy(blob.GetBufferPointer(), bytes, 0, bytes.Length);
        return bytes;
    }

    public static byte[] Compile(byte[] source)
    {
        IBlob code = null, errors = null;
        try
        {
            int hr = D3DCompile(source, new UIntPtr((uint)source.Length), "MinaRupture.fx",
                IntPtr.Zero, IntPtr.Zero, null, "fx_2_0", 0, 0, out code, out errors);
            if (hr < 0 || code == null)
                throw new InvalidOperationException(errors == null
                    ? "D3DCompile failed: " + hr : Encoding.ASCII.GetString(Read(errors)));
            return Read(code);
        }
        finally
        {
            if (errors != null) Marshal.ReleaseComObject(errors);
            if (code != null) Marshal.ReleaseComObject(code);
        }
    }
}
'@
}
$bytes = [MinaEffectCompiler]::Compile($source)
if ($bytes.Length -lt 4 -or [BitConverter]::ToUInt32($bytes, 0) -ne 4278126849) {
    throw 'Unexpected effect format. Existing file left intact.'
}
[IO.File]::WriteAllBytes($output, $bytes)
Write-Output "Built $output ($($bytes.Length) bytes)"
