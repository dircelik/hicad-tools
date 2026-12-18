param([Parameter(Mandatory=$true)][string]$HiCadRoot)
$ErrorActionPreference='Stop'
$api=Join-Path $HiCadRoot 'exe\API'
$compiler=Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (!(Test-Path -LiteralPath $compiler)) { throw '.NET Framework C# compiler was not found.' }
$names=@('ISD.Scripting','ISD.Utilities','ISD.BaseTypes','ISD.Math','ISD.CAD.Base','ISD.CAD.Contexts','ISD.CAD.Data','ISD.CAD.Interface','ISD.CAD.Creators','ISD.CAD.Modifiers','ISD.CAD.PartSrv','ISD.Core.API')
$refs=@('/r:System.Core.dll','/r:System.Drawing.dll','/r:System.Windows.Forms.dll','/r:System.Data.dll')
foreach($name in $names){
    $path=Join-Path $api ($name+'.dll')
    if (!(Test-Path -LiteralPath $path)) {throw "Missing installed SDK assembly: $name"}
    $refs+='/r:'+$path
}
$output=Join-Path $PSScriptRoot 'dist\Script'
function Compile-Tool($folder,$dll,$sources,$extra=@()) {
    $destination=Join-Path $output $folder
    New-Item -ItemType Directory -Path $destination -Force | Out-Null
    & $compiler /nologo /target:library /optimize+ /warnaserror+ /debug- ('/out:'+(Join-Path $destination $dll)) @refs @extra @sources
    if($LASTEXITCODE -ne 0){throw "Compilation failed: $folder / $dll"}
    Copy-Item -LiteralPath (Join-Path $PSScriptRoot "launchers\$folder\Main.py") -Destination $destination -Force
}
Compile-Tool 'SelectGeometricEquals' 'SelectGeometricEqualsModern20261118.dll' @(Get-ChildItem "$PSScriptRoot\src\Select-Geometric-Equals\*.cs" | ForEach-Object FullName)
Compile-Tool 'StudHoles' 'StudHolesRibbon.dll' @("$PSScriptRoot\src\Stud-Holes\Engine.cs")
Compile-Tool 'StudHoles' 'StudHolesModern20261118.dll' @("$PSScriptRoot\src\Stud-Holes\ModernCommand.cs","$PSScriptRoot\src\Stud-Holes\StudPanelView.cs") @('/r:'+(Join-Path $output 'StudHoles\StudHolesRibbon.dll'))
Compile-Tool 'OpenSinglepart' 'OpenSinglepartRibbon20261120.dll' @(Get-ChildItem "$PSScriptRoot\src\Open-Singlepart\*.cs" | ForEach-Object FullName)
Compile-Tool 'BulkAttributeEditor' 'BulkAttributeEditorRibbonR4.dll' @("$PSScriptRoot\src\Bulk-Attribute-Editor\BulkAttributeEditor.cs")
Write-Host 'Built all four tools in dist\Script. No installed files were changed.'
