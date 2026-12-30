# Builds Assisticant and Assisticant.SourceGenerators, and packs them into .\packages\release.
# Needs Windows, with msbuild, nuget and dotnet on the path.
$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $true
Set-Location (Join-Path $PSScriptRoot '..')

$version = ([xml](Get-Content NuGet\Core\assisticant.nuspec)).package.metadata.version

# The Xamarin libraries, which can no longer be built. See assisticant.nuspec.
$old = 'NuGet\Core\1.5.8'
Invoke-WebRequest https://api.nuget.org/v3-flatcontainer/assisticant/1.5.8/assisticant.1.5.8.nupkg -OutFile "$old.zip"
$hash = (Get-FileHash "$old.zip" -Algorithm SHA256).Hash
if ($hash -ne '6b8d1981ee525b8c17cea01a7f1f8a614dfae91cbe1ae810b930a48768f94fd3') {
    throw "The 1.5.8 package has an unexpected hash: $hash"
}
Expand-Archive "$old.zip" $old -Force

dotnet build Assisticant.Netstandard\Assisticant.Netstandard.csproj -c Release -v q
msbuild Assisticant\Assisticant.Framework.csproj /p:Configuration=Release /verbosity:minimal
msbuild Assisticant\Assisticant.WPF.csproj /p:Configuration=Release /verbosity:minimal

nuget pack NuGet\Core\assisticant.nuspec -OutputDirectory packages\release
dotnet pack SourceGenerators\Assisticant.SourceGenerators\Assisticant.SourceGenerators.csproj -c Release "-p:PackageVersion=$version" -o packages\release
