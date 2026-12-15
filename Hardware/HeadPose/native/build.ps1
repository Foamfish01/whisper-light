$ErrorActionPreference='Stop'
$vc = 'C:/Program Files/Microsoft Visual Studio/2022/Community/VC/Tools/MSVC/14.44.35207'
$sdk = 'C:/Program Files (x86)/Windows Kits/10'
$ver = '10.0.26100.0'
$base = $PSScriptRoot
$build = Join-Path $base 'build'
[void][System.IO.Directory]::CreateDirectory($build)
$env:TEMP = $build
$env:TMP = $build
$exe = "$vc/bin/Hostx64/x64/cl.exe"
$nativeArgs=@('/nologo','/LD','/std:c++17','/EHsc','/W4','/O2','/MT','/utf-8',"/I$vc/include","/I$sdk/Include/$ver/um","/I$sdk/Include/$ver/shared","/I$sdk/Include/$ver/ucrt","/I$sdk/Include/$ver/winrt","/Fo$build/ExternalUvc.obj","$base/ExternalUvc.cpp",'/link',"/LIBPATH:$vc/lib/x64","/LIBPATH:$sdk/Lib/$ver/um/x64","/LIBPATH:$sdk/Lib/$ver/ucrt/x64",'mf.lib','mfplat.lib','mfreadwrite.lib','mfuuid.lib','ole32.lib',"/OUT:$base/ExternalUvc.dll","/IMPLIB:$build/ExternalUvc.lib")
& $exe @nativeArgs
exit $LASTEXITCODE
