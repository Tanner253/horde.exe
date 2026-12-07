# Speaks every line of lines.txt into raw/<key>.wav with a Windows voice.
param([string]$voice = "Microsoft Zira Desktop", [int]$rate = -1)
Add-Type -AssemblyName System.Speech
$here = Split-Path -Parent $MyInvocation.MyCommand.Path
$s = New-Object System.Speech.Synthesis.SpeechSynthesizer
$s.SelectVoice($voice); $s.Rate = $rate
$fmt = New-Object System.Speech.AudioFormat.SpeechAudioFormatInfo(22050, [System.Speech.AudioFormat.AudioBitsPerSample]::Sixteen, [System.Speech.AudioFormat.AudioChannel]::Mono)
foreach ($line in Get-Content (Join-Path $here "lines.txt")) {
  $k, $t = $line.Split("|", 2)
  $s.SetOutputToWaveFile((Join-Path $here "raw\$k.wav"), $fmt)
  $s.Speak($t)
}
$s.SetOutputToNull()
"spoke"
