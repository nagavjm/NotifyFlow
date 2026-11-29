# Starts all NotifyFlow Backend APIs, Email Worker, and Angular Admin UI
# Usage: .\scripts\start-dev.ps1

$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot

$services = @(
    @{ Name = "Employee.API (:5101)"; Path = "src/Services/EmployeeService/NotifyFlow.Employee.API" },
    @{ Name = "Product.API (:5102)";  Path = "src/Services/ProductService/NotifyFlow.Product.API" },
    @{ Name = "Ticket.API (:5103)";   Path = "src/Services/TicketService/NotifyFlow.Ticket.API" },
    @{ Name = "Email.API (:5104)";    Path = "src/Services/EmailService/NotifyFlow.Email.API" },
    @{ Name = "Email.Worker";         Path = "src/Services/EmailService/NotifyFlow.Email.Worker" },
    @{ Name = "ApiGateway (:5200)";   Path = "src/ApiGateway/NotifyFlow.ApiGateway" }
)

Write-Host "Building NotifyFlow.sln..." -ForegroundColor Cyan
dotnet build "$root/NotifyFlow.sln" --no-restore --nologo

foreach ($svc in $services) {
    $projDir = Join-Path $root $svc.Path
    Write-Host "Starting $($svc.Name)..." -ForegroundColor Green
    Start-Process powershell -ArgumentList "-NoExit", "-Command", "Set-Location '$projDir'; dotnet run --no-build"
}

$uiDir = Join-Path $root "src/Frontend/notifyflow-admin"
Write-Host "Starting Angular UI (:4200)..." -ForegroundColor Yellow
Start-Process powershell -ArgumentList "-NoExit", "-Command", "Set-Location '$uiDir'; npm start"

Write-Host "`nAll NotifyFlow services launched!" -ForegroundColor Cyan
Write-Host "  Gateway : http://localhost:5200"
Write-Host "  Admin UI: http://localhost:4200"
