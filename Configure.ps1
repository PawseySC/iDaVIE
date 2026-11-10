<#
	Automated build script to configure iDaVIE for building.
	Run this script to download starlink-ast and cfitsio packages, the various Unity packages needed, install and configure the project before the manual build.
	Usage: 
		.\build.ps1 <path/to/vcpkg_toolchain> <path/to/unityEXE> [path/to/buildFolder]
		.\build.ps1 -vcpkg|vcpkgcmake <path/to/vcpkg_toolchain> -u|unity <path/to/unityEXE> -d|destination [path/to/buildFolder]
	@Param VCPKGCMAKE: the toolchain file from vcpkg, used for building the native plugins.
	@Param UNITYPATH: the Unity executable file, used for building the project.
#>

param (
	[Parameter(Mandatory, Position=0)]
	[Alias("vcpkg", "v")]
	[System.String]
	$VCPKGROOT,
	
	[Parameter(Mandatory, Position=1)]
	[Alias("unity", "u")]
	[System.String]
	$UNITYPATH
)

Set-Variable -Name VCPKGCMAKE -Value "$VCPKGROOT\scripts\buildsystems\vcpkg.cmake" -Scope Script
Set-Variable -Name VCPKGEXE -Value "$VCPKGROOT\vcpkg.exe" -Scope Script
#Test that vcpkg cmake exists and is a file
if (-not ((Test-Path $VCPKGCMAKE) -and (Test-Path -Path $VCPKGCMAKE -PathType Leaf)))
{
    Write-Host "vcpkg's Cmake file can't be found at $VCPKGCMAKE, exiting..." -ForegroundColor Red
	Set-Location ../..
	exit
}

#Test that vcpkg cmake exists and is a file
if (-not ((Test-Path $VCPKGEXE) -and (Test-Path -Path $VCPKGEXE -PathType Leaf)))
{
    Write-Host "vcpkg's executable file can't be found at $VCPKGEXE, exiting..." -ForegroundColor Red
	Set-Location ../..
	exit
}

#Test that Unity.exe exists and is a file
if (-not ((Test-Path $UNITYPATH) -and (Test-Path -Path $UNITYPATH -PathType Leaf)))
{
    Write-Host "Unity's executable file can't be found at $UNITYPATH, exiting..." -ForegroundColor Red
	Set-Location ../..
	exit
}

Write-Host "Setting vcpkg to release values..."
Add-Content -Path $VCPKGROOT\triplets\*.cmake -Value 'set(VCPKG_BUILD_TYPE release)'

Write-Progress "Installing starlink and cfitsio..."
Start-Process "$VCPKGEXE" -Wait -ArgumentList "install starlink-ast:x64-windows cfitsio:x64-windows" 

Write-Progress "Building native plugins..."
Set-Location native_plugins_cmake
$BuildFolderName = "build"
if (Test-Path $BuildFolderName)
{
    Write-Host "build folder Exists"
}
else
{
    New-Item $BuildFolderName -ItemType Directory
    Write-Host "build folder created successfully"
}
Set-Location $BuildFolderName
cmake --fresh -DCMAKE_TOOLCHAIN_FILE="$VCPKGCMAKE" -DCMAKE_BUILD_TYPE=Release ../
cmake --build . --config Release --target install
Write-Host "Native plugins built!"
Set-Location ../..
$PluginBuildFolderName = "plugin_build"
if (Test-Path $PluginBuildFolderName)
{
    Write-Host "plugin build folder exists"
}
else
{
    New-Item $PluginBuildFolderName -ItemType Directory
    Write-Host "plugin build folder created successfully"
}
Set-Location $PluginBuildFolderName

Write-Host "Downloading packages..."
Write-Progress -Activity "Downloading packages..." -Status "0% complete" -PercentComplete 0
if (Test-Path ".\nuget.unitypackage")
{
	Write-Progress "nuget.unitypackage exists already" -Status "33% complete" -PercentComplete 33
}
else
{
	Write-Progress "fetching nuget.unitypackage... " -Status "0% complete" -PercentComplete 0
	Invoke-WebRequest https://github.com/GlitchEnzo/NuGetForUnity/releases/download/v3.0.5/NugetForUnity.3.0.5.unitypackage -OutFile nuget.unitypackage
	Write-Progress "Done." -Status "33% complete" -PercentComplete 33
}

if (Test-Path ".\scroll_rect.unitypackage")
{
	Write-Progress "scroll_rect.unitypackage exists already" -Status "66% complete" -PercentComplete 66
}
else
{
	Write-Progress "fetching scroll_rect.unitypackage... " -Status "33% complete" -PercentComplete 33
	Invoke-WebRequest https://github.com/idia-astro/Recyclable-Scroll-Rect/releases/download/v1.0/recyclable-scroll-rect.unitypackage -OutFile scroll_rect.unitypackage
	Write-Progress "Done." -Status "66% complete" -PercentComplete 66
}

if (Test-Path ".\file_browser.unitypackage")
{
	Write-Progress "file_browser.unitypackage exists already" -Status "100% complete" -PercentComplete 100
}
else
{
	Write-Progress "fetching file_browser.unitypackage... " -Status "75% complete" -PercentComplete 75
	Invoke-WebRequest https://github.com/idia-astro/UnityStandaloneFileBrowser/releases/download/1.2/StandaloneFileBrowser.unitypackage -OutFile file_browser.unitypackage
	Write-Progress "Done." -Status "100% complete" -PercentComplete 100
}

Write-Host "Packages downloaded!"
Write-Host "Importing packages into project..."

Set-Location ..

Write-Progress "Importing TextMeshPro package... " -Status "0% complete" -PercentComplete 0
Start-Process "$UNITYPATH" -Wait -ArgumentList "-projectPath $PSScriptRoot -batchmode -nographics -ignorecompilererrors -logfile $PSScriptRoot\import0.log -importPackage $PSScriptRoot\plugin_build\textMeshPro-3.0.6.unitypackage -quit"
Write-Progress "TextMeshPro package imported" -Status "20% complete" -PercentComplete 20

Write-Progress "Extracting nuget.unitypackage... " -Status "25% complete" -PercentComplete 25
Start-Process "$UNITYPATH" -Wait -ArgumentList "-projectPath $PSScriptRoot -batchmode -nographics -ignorecompilererrors -logfile $PSScriptRoot\import1.log -importPackage $PSScriptRoot\plugin_build\nuget.unitypackage -quit"
Write-Progress "NuGet package imported" -Status "50% complete" -PercentComplete 50

Write-Progress "Extracting file_browser.unitypackage... " -Status "50% complete" -PercentComplete 50
Start-Process "$UNITYPATH" -Wait -ArgumentList "-projectPath $PSScriptRoot -batchmode -nographics -ignorecompilererrors -logfile $PSScriptRoot\import2.log -importPackage $PSScriptRoot\plugin_build\file_browser.unitypackage -quit"
Write-Progress "File_browser package imported" -Status "75% complete" -PercentComplete 75

Write-Progress "Extracting scroll_rect.unitypackage... " -Status "75% complete" -PercentComplete 75
Start-Process "$UNITYPATH" -Wait -ArgumentList "-projectPath $PSScriptRoot -batchmode -nographics -ignorecompilererrors -logfile $PSScriptRoot\import3.log -importPackage $PSScriptRoot\plugin_build\scroll_rect.unitypackage -quit"
Write-Progress "scroll_rect.unitypackage imported" -Status "100% complete" -PercentComplete 100
Write-Host "Packages imported."

Write-Host "Adding UPM packages to manifest..."

if (Test-Path "$PSScriptRoot\Packages\manifest.json")
{
	$Manifest = Get-Content -Path "$PSScriptRoot\Packages\manifest.json" -Raw | ConvertFrom-Json
} 
else 
{
	Write-Progress "Manifest file not found, generating a new one..."
	if (!(Test-Path "$PSScriptRoot\Packages")){
		New-Item -ItemType Directory -Path "$PSScriptRoot\Packages"
	}
	$Manifest = [pscustomobject]@{"dependencies" = [pscustomobject]@{}}
}

# UPM packages the project needs: mathematics, plus OpenXR with the Input System, XR Hands and the XR Interaction Toolkit (hand and controller visuals)
$UpmPackages = [ordered]@{
	"com.unity.mathematics" = "1.4.0"
	"com.unity.inputsystem" = "1.20.1"
	"com.unity.xr.management" = "4.7.0"
	"com.unity.xr.openxr" = "1.18.0"
	"com.unity.xr.hands" = "1.9.0"
	"com.unity.xr.interaction.toolkit" = "3.6.1"
	"com.unity.render-pipelines.universal" = "17.6.0"
}
foreach ($Package in $UpmPackages.GetEnumerator())
{
	$Manifest.dependencies | Add-Member -MemberType NoteProperty -Name $Package.Key -Value $Package.Value -Force
}

# Packages from the previous SteamVR-based setup that are no longer used
foreach ($Obsolete in @("com.valvesoftware.unity.openvr", "com.unity.xr.openvr.standalone"))
{
	$Manifest.dependencies.PSObject.Properties.Remove($Obsolete)
}

$Manifest | ConvertTo-Json -Depth 10 | Out-File "$PSScriptRoot\Packages\manifest.json" -Encoding utf8

Write-Host "Configuration complete!"