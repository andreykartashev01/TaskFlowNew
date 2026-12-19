# Публикация TaskFlow: Client, Admin, Phone, Web -> .\publish
# powershell
# cd C:\...Path...\TaskFlow
# .\publish.ps1
#
$root = Split-Path -Parent $MyInvocation.MyCommand.Path
Set-Location $root

$projects = @(
    @{ Name = "TaskFlowClient"; Exe = "Client.exe" },
    @{ Name = "TaskFlowAdmin";  Exe = "Admin.exe"  },
    @{ Name = "TaskFlowPhone";  Exe = "Phone.exe"  },
    @{ Name = "TaskFlowWeb";    Exe = "Web.exe"    }
)

$out = Join-Path $root "publish"

foreach ($p in $projects) {
    Write-Host "=== Публикация $($p.Name) ===" -ForegroundColor Cyan
    dotnet publish $p.Name -c Release -r win-x64 --self-contained true `
        -p:PublishSingleFile=true -o $out
    if ($LASTEXITCODE -ne 0) {
        Write-Host "ОШИБКА при сборке $($p.Name), останавливаюсь." -ForegroundColor Red
        exit 1
    }
}

Write-Host ""
Write-Host "Готово. Результат в: $out" -ForegroundColor Green
Get-ChildItem $out -Filter *.exe | Format-Table Name, Length -AutoSize
