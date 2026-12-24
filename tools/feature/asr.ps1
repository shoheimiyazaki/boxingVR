# Transcribe WAVs with the Japanese recognizer built into Windows (a weak cross-check of misreadings; read it together with the phonemes).
param([string]$dir, [string]$out)
Add-Type -AssemblyName System.Speech
$lines = New-Object System.Collections.Generic.List[string]
foreach ($f in Get-ChildItem $dir -Filter *.wav) {
  $e = New-Object System.Speech.Recognition.SpeechRecognitionEngine((New-Object Globalization.CultureInfo 'ja-JP'))
  $e.LoadGrammar((New-Object System.Speech.Recognition.DictationGrammar)); $e.SetInputToWaveFile($f.FullName)
  $text = ''
  try { while ($r = $e.Recognize()) { $text += $r.Text + ' / ' } } catch { }  # throws at the end of the file
  $lines.Add("$($f.BaseName)`t$text"); $e.Dispose()
}
[IO.File]::WriteAllLines($out, $lines)
