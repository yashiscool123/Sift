param(
    [Parameter(Mandatory = $true)][string]$Command,
    [Parameter(Mandatory = $true)][string]$Token,
    [string]$PipeName = 'Sift.Automation'
)

$client = $null
$writer = $null
$reader = $null
try {
    $client = [System.IO.Pipes.NamedPipeClientStream]::new('.', $PipeName, [System.IO.Pipes.PipeDirection]::InOut, [System.IO.Pipes.PipeOptions]::None)
    $client.Connect(3000)
    $writer = [System.IO.StreamWriter]::new($client, [System.Text.UTF8Encoding]::new($false), 1024, $true)
    $reader = [System.IO.StreamReader]::new($client, [System.Text.Encoding]::UTF8, $false, 1024, $true)
    $writer.AutoFlush = $true
    $writer.WriteLine("$($Command.ToUpperInvariant()) $Token")
    $reply = $reader.ReadLine()
    if ($null -eq $reply) {
        Write-Error 'Sift closed the automation pipe without a reply.'
        exit 2
    }
    Write-Output $reply
    if ($reply.StartsWith('OK')) { exit 0 } else { exit 1 }
}
catch {
    Write-Error ('Could not reach the running Sift app. Start Sift and enable Automation Control in Settings. ' + $_.Exception.Message)
    exit 2
}
finally {
    if ($reader) { $reader.Dispose() }
    if ($writer) { $writer.Dispose() }
    if ($client) { $client.Dispose() }
}
