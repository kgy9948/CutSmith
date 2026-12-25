# 합성 음성을 낱말마다 파일 하나로: tts.ps1 글파일(한 줄에 한 낱말) 폴더   (소리는 나지 않고 파일로만)
param($say, $dir)
Add-Type -AssemblyName System.Speech; $s = New-Object System.Speech.Synthesis.SpeechSynthesizer; $v = $s.GetInstalledVoices() | Where-Object { $_.Enabled -and $_.VoiceInfo.Culture.Name -eq 'ko-KR' } | Select-Object -First 1; if ($v) { $s.SelectVoice($v.VoiceInfo.Name) }
$f = New-Object System.Speech.AudioFormat.SpeechAudioFormatInfo 48000, 'Sixteen', 'Mono'; $i = 0; foreach ($w in [IO.File]::ReadAllLines($say)) { $s.SetOutputToWaveFile((Join-Path $dir ('w{0:00}.wav' -f $i)), $f); $s.Speak($w); $i++ }; $s.SetOutputToNull(); $s.Dispose()
