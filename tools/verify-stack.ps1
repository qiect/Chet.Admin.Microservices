param(
    [switch]$SkipBuild
)

$ErrorActionPreference = 'Stop'
$repositoryRoot = Split-Path -Parent $PSScriptRoot
$solution = Join-Path $repositoryRoot 'Chet.Admin.Microservices.slnx'
$gatewayProject = Join-Path $repositoryRoot 'apps\gateway\src\Chet.Admin.Gateway\Chet.Admin.Gateway.csproj'
$runId = [Guid]::NewGuid().ToString('N')
$tempDir = Join-Path $env:TEMP "chet-verify-$runId"
$uploadDir = Join-Path $tempDir 'uploads'
New-Item -ItemType Directory -Path $uploadDir -Force | Out-Null

$serviceProjects = @(
    @{ Key = 'identity'; Project = 'services\identity\src\Chet.Admin.Identity.Api\Chet.Admin.Identity.Api.csproj' },
    @{ Key = 'notification'; Project = 'services\notification\src\Chet.Admin.Notification.Api\Chet.Admin.Notification.Api.csproj' },
    @{ Key = 'authorization'; Project = 'services\authorization\src\Chet.Admin.Authorization.Api\Chet.Admin.Authorization.Api.csproj' },
    @{ Key = 'organization'; Project = 'services\organization\src\Chet.Admin.Organization.Api\Chet.Admin.Organization.Api.csproj' },
    @{ Key = 'settings'; Project = 'services\settings\src\Chet.Admin.Settings.Api\Chet.Admin.Settings.Api.csproj' },
    @{ Key = 'audit'; Project = 'services\audit\src\Chet.Admin.Audit.Api\Chet.Admin.Audit.Api.csproj' },
    @{ Key = 'files'; Project = 'services\files\src\Chet.Admin.Files.Api\Chet.Admin.Files.Api.csproj' }
)

$jobs = @()
$gatewayUrl = 'http://127.0.0.1:5100'

function Assert-Smoke {
    param([bool]$Condition, [string]$Message)
    if (-not $Condition) {
        throw $Message
    }
}

try {
    if (-not $SkipBuild) {
        dotnet restore $solution -p:RestoreDisableParallel=true -m:1
        dotnet build $solution --no-restore -p:NuGetAudit=false -m:1 -v minimal
        dotnet test $solution --no-restore --no-build -p:NuGetAudit=false -m:1 -v minimal
    }

    foreach ($service in $serviceProjects) {
        $projectPath = Join-Path $repositoryRoot $service.Project
        $databasePath = Join-Path $tempDir "$($service.Key).db"
        $jobs += Start-Job -ScriptBlock {
            param($project, $databasePath, $uploadDir)
            $env:ASPNETCORE_ENVIRONMENT = 'Development'
            $env:ConnectionStrings__DefaultConnection = "Data Source=$databasePath"
            $env:Storage__UploadsPath = $uploadDir
            $env:AppSettings__Captcha__Enabled = 'false'
            dotnet run --no-build --no-launch-profile --project $project
        } -ArgumentList $projectPath, $databasePath, $uploadDir
    }

    $jobs += Start-Job -ScriptBlock {
        param($project)
        $env:ASPNETCORE_ENVIRONMENT = 'Development'
        dotnet run --no-build --no-launch-profile --project $project
    } -ArgumentList $gatewayProject

    $ready = $false
    for ($attempt = 0; $attempt -lt 40; $attempt++) {
        Start-Sleep -Seconds 1
        try {
            $health = Invoke-WebRequest -Uri "$gatewayUrl/health" -UseBasicParsing -TimeoutSec 2
            if ($health.StatusCode -eq 200) {
                $ready = $true
                break
            }
        }
        catch {
        }
    }

    Assert-Smoke $ready 'Gateway health check failed.'

    $loginBody = @{ email = 'admin@example.com'; password = 'Admin@123' } | ConvertTo-Json
    $login = $null
    for ($attempt = 0; $attempt -lt 45; $attempt++) {
        Start-Sleep -Seconds 1
        try {
            $response = Invoke-RestMethod -Uri "$gatewayUrl/api/v1/auth/login" -Method Post -ContentType 'application/json' -Body $loginBody -TimeoutSec 5
            if ($response.success -eq $true -and $response.data.accessToken) {
                $login = $response
                break
            }
        }
        catch {
        }
    }

    Assert-Smoke ($null -ne $login) 'Login through gateway failed.'
    $headers = @{ Authorization = "Bearer $($login.data.accessToken)" }

    $userInfo = Invoke-RestMethod -Uri "$gatewayUrl/api/v1/auth/user-info" -Headers $headers
    Assert-Smoke ($userInfo.success -eq $true -and $userInfo.data.id -eq 1) 'User info smoke test failed.'
    Assert-Smoke ($userInfo.data.roles -contains 'admin') 'User info roles are missing admin role.'

    $codes = Invoke-RestMethod -Uri "$gatewayUrl/api/v1/auth/codes" -Headers $headers
    Assert-Smoke ($codes.success -eq $true -and ($codes.data -contains 'system:user:list')) 'Access codes smoke test failed.'

    $profile = Invoke-RestMethod -Uri "$gatewayUrl/api/v1/auth/profile" -Headers $headers
    Assert-Smoke ($profile.success -eq $true -and $profile.data.email -eq 'admin@example.com') 'Profile smoke test failed (Identity + Authorization + Organization).'

    $users = Invoke-RestMethod -Uri "$gatewayUrl/api/v1/users/paged?pageNumber=1&pageSize=10" -Headers $headers
    Assert-Smoke ($users.success -eq $true -and $users.data.metadata.totalCount -ge 2) 'Users paged smoke test failed.'

    $roles = Invoke-RestMethod -Uri "$gatewayUrl/api/v1/roles" -Headers $headers
    Assert-Smoke ($roles.success -eq $true -and $roles.data.Count -ge 2) 'Roles smoke test failed.'

    $menus = Invoke-RestMethod -Uri "$gatewayUrl/api/v1/menus/tree" -Headers $headers
    Assert-Smoke ($menus.success -eq $true -and $menus.data.Count -ge 1) 'Menus tree smoke test failed.'

    $departments = Invoke-RestMethod -Uri "$gatewayUrl/api/v1/departments/tree" -Headers $headers
    Assert-Smoke ($departments.success -eq $true -and $departments.data.Count -ge 1) 'Departments tree smoke test failed.'

    $dictionary = Invoke-RestMethod -Uri "$gatewayUrl/api/v1/dictionaries/code/menu_type" -Headers $headers
    Assert-Smoke ($dictionary.success -eq $true -and $dictionary.data.Count -eq 3) 'Dictionaries smoke test failed.'

    $stats = Invoke-RestMethod -Uri "$gatewayUrl/api/v1/dashboard/stats" -Headers $headers
    Assert-Smoke ($stats.success -eq $true -and $stats.data.userCount -ge 2 -and $stats.data.roleCount -ge 2 -and $stats.data.menuCount -ge 10 -and $stats.data.departmentCount -ge 2) 'Dashboard stats smoke test failed.'

    $trend = Invoke-RestMethod -Uri "$gatewayUrl/api/v1/dashboard/trend?days=7" -Headers $headers
    Assert-Smoke ($trend.success -eq $true -and $trend.data.items.Count -eq 7) 'Dashboard trend smoke test failed.'

    $noticeBody = @{ title = 'Verify Notice'; content = 'Gateway smoke test'; type = 'Notification'; priority = 'Normal'; isGlobal = $true } | ConvertTo-Json
    $notice = Invoke-RestMethod -Uri "$gatewayUrl/api/v1/notifications" -Method Post -Headers $headers -ContentType 'application/json' -Body $noticeBody
    Assert-Smoke ($notice.success -eq $true -and $notice.data.id -gt 0) 'Notification create smoke test failed.'

    $myNotices = Invoke-RestMethod -Uri "$gatewayUrl/api/v1/notifications/my?pageNumber=1&pageSize=10" -Headers $headers
    Assert-Smoke ($myNotices.success -eq $true -and $myNotices.data.metadata.totalCount -ge 1) 'My notifications smoke test failed.'

    $unread = Invoke-RestMethod -Uri "$gatewayUrl/api/v1/notifications/unread-count" -Headers $headers
    Assert-Smoke ($unread.success -eq $true -and $unread.data.count -ge 1) 'Unread notifications smoke test failed.'

    $auditLogs = Invoke-RestMethod -Uri "$gatewayUrl/api/v1/auditlogs/paged?pageNumber=1&pageSize=10" -Headers $headers
    Assert-Smoke ($auditLogs.success -eq $true -and $auditLogs.data.metadata.totalCount -ge 1) 'Audit logs smoke test failed.'

    $files = Invoke-RestMethod -Uri "$gatewayUrl/api/v1/files?pageNumber=1&pageSize=10" -Headers $headers
    Assert-Smoke ($files.success -eq $true) 'Files list smoke test failed.'

    $curl = Get-Command curl.exe -ErrorAction SilentlyContinue
    if ($null -ne $curl) {
        $sampleFile = Join-Path $tempDir 'smoke.txt'
        Set-Content -Path $sampleFile -Value 'hello chet microservices' -Encoding Ascii
        $uploadJson = & $curl.Source -s -X POST "$gatewayUrl/api/v1/files/upload" -H "Authorization: Bearer $($login.data.accessToken)" -F "file=@$sampleFile;type=text/plain"
        $uploaded = $uploadJson | ConvertFrom-Json
        Assert-Smoke ($uploaded.success -eq $true -and $uploaded.data.id -gt 0) 'File upload smoke test failed.'
        $downloaded = & $curl.Source -s "$gatewayUrl/api/v1/files/$($uploaded.data.id)/download" -H "Authorization: Bearer $($login.data.accessToken)"
        Assert-Smoke ($downloaded -eq 'hello chet microservices') 'File download smoke test failed.'
        $deleted = Invoke-RestMethod -Uri "$gatewayUrl/api/v1/files/$($uploaded.data.id)" -Method Delete -Headers $headers
        Assert-Smoke ($deleted.success -eq $true) 'File delete smoke test failed.'
    }

    Write-Host 'Microservices stack verification passed: gateway, identity, authorization, organization, settings, notification, audit and files are working.'
}
finally {
    foreach ($job in $jobs) {
        Stop-Job $job -ErrorAction SilentlyContinue
        Remove-Job $job -Force -ErrorAction SilentlyContinue
    }

    Start-Sleep -Milliseconds 500
    for ($attempt = 0; $attempt -lt 5; $attempt++) {
        try {
            if (Test-Path $tempDir) {
                Remove-Item -Path $tempDir -Recurse -Force
            }
            break
        }
        catch {
            Start-Sleep -Milliseconds 500
        }
    }
}
