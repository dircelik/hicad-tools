param(
    [Parameter(Mandatory=$true)][string]$HiCadRoot,
    [string]$ProfileRoot=(Join-Path $env:APPDATA 'ISD Software und Systeme\HiCAD 2026'),
    [switch]$Preview
)
$ErrorActionPreference='Stop'
$HiCadRoot=[IO.Path]::GetFullPath($HiCadRoot)
$ProfileRoot=[IO.Path]::GetFullPath($ProfileRoot)
if(!(Test-Path -LiteralPath (Join-Path $HiCadRoot 'exe\API\ISD.Scripting.dll'))){throw 'Not a recognized HiCAD installation.'}
if(!(Test-Path -LiteralPath $ProfileRoot -PathType Container)){throw 'Start HiCAD once to create its user profile, then close it.'}
if(@(Get-Process -ErrorAction SilentlyContinue | Where-Object {$_.ProcessName -match '^HiCAD'}).Count -and !$Preview){throw 'Close HiCAD before installing.'}
$commands=@{
    SelectGeometricEquals=@('Main.py','SelectGeometricEqualsModern20261118.dll')
    StudHoles=@('Main.py','StudHolesRibbon.dll','StudHolesModern20261118.dll')
    OpenSinglepart=@('Main.py','OpenSinglepartRibbon20261120.dll')
    BulkAttributeEditor=@('Main.py','BulkAttributeEditorRibbonR4.dll')
}
$plan=@()
foreach($command in $commands.Keys){foreach($name in $commands[$command]){
    $source=Join-Path $PSScriptRoot "dist\Script\$command\$name"
    if(!(Test-Path -LiteralPath $source -PathType Leaf)){throw 'Build all tools before installation.'}
    $plan+=@{Source=$source;Target=(Join-Path $HiCadRoot "Script\$command\$name");Backup="Script\$command\$name"}
}}
foreach($icon in Get-ChildItem -LiteralPath (Join-Path $PSScriptRoot 'assets\icons') -File){
    $plan+=@{Source=$icon.FullName;Target=(Join-Path $HiCadRoot ('pmu\image\'+$icon.Name));Backup=('icons\'+$icon.Name)}
}
$idsPath=Join-Path $ProfileRoot 'Hi_2026_IDs.txt'
if(!(Test-Path -LiteralPath $idsPath)){throw 'HiCAD command-ID file is missing from the selected profile.'}
# StreamReader detects BOMs and retains the original encoding when writing.
$reader=New-Object IO.StreamReader($idsPath,$true)
try {$ids=$reader.ReadToEnd();$encoding=$reader.CurrentEncoding} finally {$reader.Dispose()}
$used=@{}
foreach($match in [regex]::Matches($ids,'(?m)=([0-9]+)\s*$')){$used[[int]$match.Groups[1].Value]=$true}
foreach($command in $commands.Keys){
    $key='Script.Py.'+$command
    $matches=[regex]::Matches($ids,'(?m)^'+[regex]::Escape($key)+'=([0-9]+)\s*$')
    if($matches.Count -gt 1){throw "Duplicate command mapping: $key"}
    if(!$matches.Count){
        $id=49604
        while($used.ContainsKey($id) -and $id -le 59999){$id++}
        if($id -gt 59999){throw 'No unused custom command ID found.'}
        $used[$id]=$true
        $ids=$ids.TrimEnd()+"`r`n"+$key+'='+$id+"`r`n"
    }
}
$ribbons=@(Get-ChildItem -LiteralPath $ProfileRoot -Filter '_UserRibbon-*.HRB' -File | Where-Object {
    (Get-Content -LiteralPath $_.FullName -TotalCount 1) -match 'NAME="Selection Tools"'
})
if($ribbons.Count -gt 1){throw 'More than one Selection Tools ribbon exists. Resolve the duplicate before installing.'}
if($ribbons.Count){$ribbonPath=$ribbons[0].FullName}else{
    $index=1
    do {$ribbonPath=Join-Path $ProfileRoot "_UserRibbon-$index.HRB";$index++}while(Test-Path -LiteralPath $ribbonPath)
}
$plan+=@{Source=(Join-Path $PSScriptRoot 'ribbon\SelectionTools.urb');Target=$ribbonPath;Backup=('Profile\'+[IO.Path]::GetFileName($ribbonPath))}
Write-Host ('Plan: '+$plan.Count+' payload files, four command mappings and Selection Tools ribbon.')
if($Preview){Write-Host 'Preview only. No installation or profile files changed.';return}
$backup=Join-Path $PSScriptRoot ('Backups\'+(Get-Date -Format 'yyyyMMdd-HHmmss-fff'))
New-Item -ItemType Directory -Path $backup -Force | Out-Null
$plan+=@{Source=$null;Target=$idsPath;Backup='Profile\Hi_2026_IDs.txt'}
$records=@()
# Back up and verify every existing destination before any destination is changed.
foreach($entry in $plan){
    $exists=Test-Path -LiteralPath $entry.Target
    $copy=Join-Path $backup $entry.Backup
    if($exists){
        New-Item -ItemType Directory -Path (Split-Path $copy) -Force | Out-Null
        Copy-Item -LiteralPath $entry.Target -Destination $copy
        if((Get-FileHash -LiteralPath $entry.Target).Hash -ne (Get-FileHash -LiteralPath $copy).Hash){throw 'Backup hash verification failed.'}
    }
    $records+=@{Target=$entry.Target;Backup=$entry.Backup;Existed=$exists}
}
$records | ConvertTo-Json -Depth 4 | Set-Content -LiteralPath (Join-Path $backup 'restore-manifest.json') -Encoding UTF8
try {
    foreach($entry in $plan){
        New-Item -ItemType Directory -Path (Split-Path $entry.Target) -Force | Out-Null
        if($entry.Source){
            Copy-Item -LiteralPath $entry.Source -Destination $entry.Target -Force
            Unblock-File -LiteralPath $entry.Target
            if((Get-FileHash -LiteralPath $entry.Source).Hash -ne (Get-FileHash -LiteralPath $entry.Target).Hash){throw 'Installed payload hash verification failed.'}
        }else{[IO.File]::WriteAllText($entry.Target,$ids,$encoding)}
    }
}catch{
    $failure=$_
    foreach($record in $records){
        if($record.Existed){Copy-Item -LiteralPath (Join-Path $backup $record.Backup) -Destination $record.Target -Force}
        elseif(Test-Path -LiteralPath $record.Target){Remove-Item -LiteralPath $record.Target}
    }
    throw $failure
}
Write-Host "Installed. Restart HiCAD. Verified originals are backed up in: $backup"
