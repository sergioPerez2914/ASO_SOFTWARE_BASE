#Requires -Version 5.1
#Requires -Modules ScheduledTasks
[CmdletBinding()]
param(
    [string] $Ejecutable = (Join-Path $env:LOCALAPPDATA 'SoftwareASO\current\ASO.Desktop.exe'),
    [ValidatePattern('^([01]\d|2[0-3]):[0-5]\d$')]
    [string] $Hora = '18:00',
    [pscredential] $Credencial
)

$ErrorActionPreference = 'Stop'
$archivoAso = Get-Item -LiteralPath $Ejecutable
if ($archivoAso.PSIsContainer -or $archivoAso.Name -ne 'ASO.Desktop.exe') {
    throw 'Indica la ruta del ASO.Desktop.exe instalado.'
}

$identidadAso = [System.Security.Principal.WindowsIdentity]::GetCurrent()
if (!$Credencial) {
    $Credencial = Get-Credential -UserName $identidadAso.Name -Message 'Introduce la contrasena de Windows de la cuenta que usa ASO y es propietaria de LocalDB.'
}
if (!$Credencial) {
    throw 'Se necesita la credencial de Windows para ejecutar la tarea con la sesion cerrada.'
}

$cuentaAso = [System.Security.Principal.NTAccount]::new($Credencial.UserName)
$sidAso = $cuentaAso.Translate([System.Security.Principal.SecurityIdentifier])
if ($sidAso.Value -ne $identidadAso.User.Value) {
    throw 'Ejecuta el script desde la cuenta de Windows que instalo ASO y es propietaria de LocalDB.'
}

$inicioAso = [DateTime]::Today.Add([TimeSpan]::ParseExact($Hora, 'hh\:mm', [Globalization.CultureInfo]::InvariantCulture))
$accionAso = New-ScheduledTaskAction -Execute $archivoAso.FullName -Argument '--respaldar' -WorkingDirectory $archivoAso.DirectoryName
$disparadorAso = New-ScheduledTaskTrigger -Daily -At $inicioAso
$parametrosTarea = @{
    StartWhenAvailable = $true
    MultipleInstances = 'IgnoreNew'
    RestartCount = 3
    RestartInterval = (New-TimeSpan -Minutes 30)
    ExecutionTimeLimit = (New-TimeSpan -Hours 3)
    AllowStartIfOnBatteries = $true
    DontStopIfGoingOnBatteries = $true
}
$ajustesAso = New-ScheduledTaskSettingsSet @parametrosTarea
$nombreAso = "ASO - Respaldo diario - $($sidAso.Value)"

# Windows administra la credencial de la tarea.
$registroTarea = @{
    TaskName = $nombreAso
    Action = $accionAso
    Trigger = $disparadorAso
    Settings = $ajustesAso
    Description = 'Verifica y guarda una copia diaria de la base LocalDB de Software ASO.'
    User = $cuentaAso.Value
    Password = $Credencial.GetNetworkCredential().Password
    RunLevel = 'Limited'
    Force = $true
}
try {
    Register-ScheduledTask @registroTarea | Out-Null
} finally {
    $registroTarea.Remove('Password')
}

Get-ScheduledTask -TaskName $nombreAso | Select-Object TaskName, State
