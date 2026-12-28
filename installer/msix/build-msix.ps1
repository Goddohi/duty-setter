# Requires Windows PowerShell 5.1 or later and the Windows SDK.
[CmdletBinding()]
param(
    [string]$PublishDirectory,
    [string]$OutputDirectory,
    [ValidatePattern('^[A-Za-z0-9.-]{3,50}$')]
    [string]$IdentityName = 'Dohi.DutySetterDohi',
    [ValidateNotNullOrEmpty()]
    [string]$Publisher = 'CN=E48A1617-7247-4DD8-BB45-93E40961D6D4',
    [ValidateNotNullOrEmpty()]
    [string]$PublisherDisplayName = 'Dohi',
    [string]$SdkBin,
    [switch]$ForStore,
    [switch]$SignForLocalTest,
    [ValidateNotNullOrEmpty()]
    [string]$DisplayName = 'Duty Setter_Dohi'
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
$repo = (Resolve-Path -LiteralPath (Join-Path $PSScriptRoot '../..')).Path
$props = New-Object System.Xml.XmlDocument
$props.Load((Join-Path $repo 'Directory.Build.props'))
$releaseVersion = $props.SelectSingleNode('/Project/PropertyGroup/DutySetterVersion').InnerText
$msixVersion = "$releaseVersion.0"

$manifest = New-Object System.Xml.XmlDocument
$manifest.Load((Join-Path $PSScriptRoot 'AppxManifest.xml'))
if ($ForStore -and ($IdentityName -cne $manifest.Package.Identity.Name -or
        $Publisher -cne $manifest.Package.Identity.Publisher -or
        $PublisherDisplayName -cne $manifest.Package.Properties.PublisherDisplayName -or
        -not [string]::Equals($DisplayName, $manifest.Package.Properties.DisplayName, [StringComparison]::Ordinal))) {
    throw 'The Store identity and display name must match the Partner Center values in AppxManifest.xml.'
}
if ($SignForLocalTest) {
    if ($ForStore -or $PSBoundParameters.ContainsKey('IdentityName') -or
            $PSBoundParameters.ContainsKey('Publisher') -or $PSBoundParameters.ContainsKey('PublisherDisplayName')) {
        throw 'Local signing uses a separate test identity. Omit -ForStore and identity overrides.'
    }
    $IdentityName = 'DutySetter.LocalTest'
    $Publisher = 'CN=DutySetter.LocalTest'
    $PublisherDisplayName = 'DutySetter Local Test'
}
# Validate the publisher as a certificate subject before passing it to MakeAppx.
$publisherSubject = [System.Security.Cryptography.X509Certificates.X500DistinguishedName]::new($Publisher)

function Find-SdkTool([string]$Name) {
    if ($SdkBin) {
        return (Resolve-Path -LiteralPath (Join-Path $SdkBin $Name)).Path
    }
    $roots = @(
        (Get-ItemPropertyValue 'HKLM:\SOFTWARE\Microsoft\Windows Kits\Installed Roots' -Name KitsRoot10 -ErrorAction SilentlyContinue)
        (Get-ItemPropertyValue 'HKLM:\SOFTWARE\WOW6432Node\Microsoft\Windows Kits\Installed Roots' -Name KitsRoot10 -ErrorAction SilentlyContinue)
        "${env:ProgramFiles(x86)}\Windows Kits\10"
    ) | Where-Object { $_ } | Select-Object -Unique
    $versions = foreach ($root in $roots) {
        $bin = Join-Path $root 'bin'
        if (Test-Path -LiteralPath $bin -PathType Container) {
            Get-ChildItem -LiteralPath $bin -Directory | Where-Object Name -Match '^\d+\.\d+\.\d+\.\d+$'
        }
    }
    foreach ($version in ($versions | Sort-Object { [version]$_.Name } -Descending)) {
        $tool = Join-Path $version.FullName "x64\$Name"
        if (Test-Path -LiteralPath $tool -PathType Leaf) { return $tool }
    }
    $onPath = Get-Command $Name -CommandType Application -ErrorAction SilentlyContinue | Select-Object -First 1
    if ($onPath) { return $onPath.Source }
    throw "Windows SDK $Name not found. Install the SDK or pass -SdkBin with its x64 bin directory."
}

if (-not $PublishDirectory) { $PublishDirectory = Join-Path $repo 'publish/win-x64' }
if (-not $OutputDirectory) { $OutputDirectory = Join-Path $repo "artifacts/release-$releaseVersion" }
$publish = (Resolve-Path -LiteralPath $PublishDirectory).Path.TrimEnd('\')
$output = [IO.Path]::GetFullPath($OutputDirectory).TrimEnd('\')
if ("$output\".StartsWith("$publish\", [StringComparison]::OrdinalIgnoreCase)) {
    throw 'The MSIX output directory must be outside the publish payload.'
}
foreach ($required in @('DutySetter.App.exe', 'DutySetter.App.runtimeconfig.json', 'coreclr.dll',
        'hostfxr.dll', 'PresentationFramework.dll', 'THIRD-PARTY-NOTICES.md')) {
    if (-not (Test-Path -LiteralPath (Join-Path $publish $required) -PathType Leaf)) {
        throw "A self-contained win-x64 publish with license notices is required. Missing $required."
    }
}
$exe = [Diagnostics.FileVersionInfo]::GetVersionInfo((Join-Path $publish 'DutySetter.App.exe'))
if ($exe.FileVersion -ne $msixVersion -or $exe.ProductVersion -ne $releaseVersion) {
    throw "Publish DutySetter.App $releaseVersion before packaging. Found $($exe.FileVersion), $($exe.ProductVersion)."
}

$makeAppx = Find-SdkTool 'makeappx.exe'
$makePri = Find-SdkTool 'makepri.exe'
$artifactRoot = Join-Path $repo "artifacts/release-$releaseVersion"
$work = Join-Path $artifactRoot ('build/msix-' + [Guid]::NewGuid().ToString('N'))
$resourceRoot = Join-Path $work 'resources'
$logos = Join-Path $resourceRoot 'Assets'
[IO.Directory]::CreateDirectory($logos) | Out-Null
[IO.Directory]::CreateDirectory($output) | Out-Null

$manifest.Package.Identity.SetAttribute('Name', $IdentityName)
$manifest.Package.Identity.SetAttribute('Publisher', $Publisher)
$manifest.Package.Identity.SetAttribute('Version', $msixVersion)
$manifest.Package.Properties.DisplayName = $DisplayName
$manifest.Package.Properties.PublisherDisplayName = $PublisherDisplayName
$manifestPath = Join-Path $work 'AppxManifest.xml'
$manifest.Save($manifestPath)

Add-Type -AssemblyName System.Drawing
# Read the PNG frame directly so Windows PowerShell's GDI+ icon converter
# preserves the alpha channel of the 256 px Design frame.
$icon = [IO.File]::ReadAllBytes((Join-Path $repo 'src/DutySetter.App/Assets/app.ico'))
$frame = $null
for ($i = 0; $i -lt [BitConverter]::ToUInt16($icon, 4); $i++) {
    $entry = 6 + 16 * $i
    if ($icon[$entry] -ne 0 -or $icon[$entry + 1] -ne 0) { continue }
    $size = [BitConverter]::ToUInt32($icon, $entry + 8)
    $offset = [BitConverter]::ToUInt32($icon, $entry + 12)
    if ($size -lt 8 -or ([long]$offset + $size) -gt $icon.Length) { continue }
    if ([BitConverter]::ToString($icon, $offset, 8) -ne '89-50-4E-47-0D-0A-1A-0A') { continue }
    $frame = [IO.MemoryStream]::new($icon, $offset, $size, $false)
    break
}
if ($null -eq $frame) { throw 'The Design icon must include a 256 px PNG frame.' }
try {
    $art = [Drawing.Image]::FromStream($frame, $false, $true)
    try {
        if ($art.Width -ne 256 -or $art.Height -ne 256) { throw 'The Design icon must include a 256 px frame.' }
        $sizes = [ordered]@{
            'StoreLogo.png' = @(50, 50)
            'Square44x44Logo.png' = @(44, 44)
            'Square150x150Logo.png' = @(150, 150)
            'Wide310x150Logo.png' = @(310, 150)
        }
        foreach ($base in @(44, 150)) {
            foreach ($scale in @(200, 400)) {
                $pixels = [int]($base * $scale / 100)
                $sizes["Square${base}x${base}Logo.scale-$scale.png"] = @($pixels, $pixels)
            }
        }
        foreach ($pixels in @(16, 20, 24, 30, 32, 36, 40, 48, 60, 64, 72, 80, 96, 256)) {
            foreach ($variant in @('', '_altform-unplated', '_altform-lightunplated')) {
                $sizes["Square44x44Logo.targetsize-${pixels}${variant}.png"] = @($pixels, $pixels)
            }
        }
        foreach ($name in $sizes.Keys) {
            $width, $height = $sizes[$name]
            $side = [Math]::Min($width, $height)
            if ($name -notlike '*.targetsize-*') { $side = [int][Math]::Floor($side * 0.8) }
            $canvas = [Drawing.Bitmap]::new($width, $height, [Drawing.Imaging.PixelFormat]::Format32bppArgb)
            try {
                $graphics = [Drawing.Graphics]::FromImage($canvas)
                try {
                    $graphics.Clear([Drawing.Color]::Transparent)
                    $graphics.InterpolationMode = [Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
                    $left = [int]([Math]::Floor(($width - $side) / 2))
                    $top = [int]([Math]::Floor(($height - $side) / 2))
                    $graphics.DrawImage($art, $left, $top, $side, $side)
                    $canvas.Save((Join-Path $logos $name), [Drawing.Imaging.ImageFormat]::Png)
                } finally { $graphics.Dispose() }
            } finally { $canvas.Dispose() }
        }
    } finally { $art.Dispose() }
} finally { $frame.Dispose() }

$priConfig = Join-Path $work 'priconfig.xml'
$priPath = Join-Path $work 'resources.pri'
& $makePri createconfig /cf $priConfig /dq ko-KR /pv 10.0.0
if ($LASTEXITCODE -ne 0) { throw "MakePri createconfig exited with code $LASTEXITCODE." }
$config = New-Object System.Xml.XmlDocument
$config.Load($priConfig)
# Keep every icon qualifier in the single x64 package.
$packaging = $config.SelectSingleNode('/resources/packaging')
if ($packaging) { $packaging.ParentNode.RemoveChild($packaging) | Out-Null }
$config.Save($priConfig)
& $makePri new /pr $resourceRoot /cf $priConfig /in $IdentityName /of $priPath
if ($LASTEXITCODE -ne 0) { throw "MakePri new exited with code $LASTEXITCODE." }

$mapping = Join-Path $work 'makeappx.map'
$entries = @('[Files]', ('"{0}" "AppxManifest.xml"' -f $manifestPath), ('"{0}" "resources.pri"' -f $priPath))
$entries += Get-ChildItem -LiteralPath $logos -File | ForEach-Object {
    '"{0}" "Assets\{1}"' -f $_.FullName, $_.Name
}
$entries += Get-ChildItem -LiteralPath $publish -Recurse -File | Where-Object Extension -ne '.pdb' | Sort-Object FullName | ForEach-Object {
    '"{0}" "{1}"' -f $_.FullName, $_.FullName.Substring($publish.Length + 1)
}
[IO.File]::WriteAllLines($mapping, [string[]]$entries, [Text.Encoding]::Unicode)
if ($SignForLocalTest) {
    $msix = Join-Path $work 'local-test-unsigned.msix'
} else {
    $msix = Join-Path $output "DutySetter-$releaseVersion-x64.msix"
}
& $makeAppx pack /f $mapping /p $msix /o
if ($LASTEXITCODE -ne 0) { throw "MakeAppx exited with code $LASTEXITCODE." }
Write-Host "MSIX: $msix"

if ($SignForLocalTest) {
    $signTool = Find-SdkTool 'signtool.exe'
    $testOutput = Join-Path $artifactRoot 'local-test'
    [IO.Directory]::CreateDirectory($testOutput) | Out-Null
    $signed = Join-Path $testOutput "DutySetter-$releaseVersion-x64-local-test.msix"
    $certPath = Join-Path $testOutput 'DutySetter-local-test.cer'
    $pfx = Join-Path $work 'local-test.pfx'
    $password = [Guid]::NewGuid().ToString('N')
    $key = [System.Security.Cryptography.RSA]::Create(2048)
    try {
        $request = [System.Security.Cryptography.X509Certificates.CertificateRequest]::new($publisherSubject, $key,
            [System.Security.Cryptography.HashAlgorithmName]::SHA256, [System.Security.Cryptography.RSASignaturePadding]::Pkcs1)
        $usages = [System.Security.Cryptography.OidCollection]::new()
        $usages.Add([System.Security.Cryptography.Oid]::new('1.3.6.1.5.5.7.3.3')) | Out-Null
        $request.CertificateExtensions.Add([System.Security.Cryptography.X509Certificates.X509EnhancedKeyUsageExtension]::new($usages, $true))
        $request.CertificateExtensions.Add([System.Security.Cryptography.X509Certificates.X509KeyUsageExtension]::new(
            [System.Security.Cryptography.X509Certificates.X509KeyUsageFlags]::DigitalSignature, $true))
        $cert = $request.CreateSelfSigned([DateTimeOffset]::UtcNow.AddMinutes(-5), [DateTimeOffset]::UtcNow.AddDays(30))
        try {
            [IO.File]::WriteAllBytes($pfx, $cert.Export([System.Security.Cryptography.X509Certificates.X509ContentType]::Pfx, $password))
            Copy-Item -LiteralPath $msix -Destination $signed -Force
            & $signTool sign /fd SHA256 /f $pfx /p $password $signed
            if ($LASTEXITCODE -ne 0) { throw "SignTool exited with code $LASTEXITCODE." }
            [IO.File]::WriteAllBytes($certPath, $cert.Export([System.Security.Cryptography.X509Certificates.X509ContentType]::Cert))
        } finally { $cert.Dispose() }
    } finally {
        $key.Dispose()
        [IO.File]::Delete($pfx)
    }
    Write-Host "Local test package: $signed"
    Write-Host "Public test certificate: $certPath"
}
