param([switch]$RemixGuard)
$ErrorActionPreference='Stop'
$folder='Assets/Audio/SoundFiles/CreatureLibrary'
[void][IO.Directory]::CreateDirectory($folder)
$hashes=@{}
foreach($f in Get-ChildItem Logs/CreatureTakes -File | Where-Object Extension -in '.wav','.mp3'){
 $hash=(Get-FileHash -LiteralPath $f.FullName).Hash
 if($hashes[$hash]){Write-Host "Duplicate $($f.Name)";continue}
 $hashes[$hash]=1
 $name=$f.BaseName
 if($name.StartsWith("Reel_") -or ($name.StartsWith("Bed_") -and $name -notin "Bed_Barracks","Bed_Library","Bed_Pit","Bed_Prison","Bed_Sewer","Bed_Shrine")){continue}
 $path="$folder/$name.wav"
 if((Test-Path $path) -and !($RemixGuard -and $name.StartsWith('Guard_'))){continue}
 $bed=$name.StartsWith('Bed_')
 $target=if($bed){-32}elseif($name -match '_Step_'){-27}elseif($name -match '^(Guard|Metal|Bone|Water)_'){-20}else{-21}
 $filter=if($bed){'highpass=f=32'}else{'highpass=f=48,silenceremove=start_periods=1:start_duration=0.008:start_threshold=-49dB:start_silence=0.012,afade=t=in:d=0.004,areverse,afade=t=in:d=0.035,areverse'}
 $channels=if($bed){2}else{1}
 $stats=(ffmpeg -hide_banner -nostats -i $f.FullName -af "aformat=channel_layouts=$(if($bed){'stereo'}else{'mono'}),$filter,apad=pad_dur=0.4,ebur128=peak=true:framelog=verbose" -f null - 2>&1 | Out-String)
 $lu=[regex]::Matches($stats,'I:\s+([-\d.]+) LUFS')[-1].Groups[1].Value
 $peak=[regex]::Match($stats,'Peak:\s+([-\d.]+) dBFS').Groups[1].Value
 if(!$peak -or !$lu -or [double]$lu -lt -60){Write-Host "Check $name";continue}
 $gain=[Math]::Round([Math]::Min(-5-[double]$peak,$target-[double]$lu),2)
 $post=''
 if($name.StartsWith('Guard_')){
   # Control narrow metallic transients before matching loudness.
   $post=',aresample=44100,alimiter=limit=0.64:attack=2:release=32:level=false:latency=true'
   $gain=$target-[double]$lu
   for($pass=0;$pass -lt 3;$pass++){
     $stats=ffmpeg -hide_banner -nostats -i $f.FullName -af "aformat=channel_layouts=mono,$filter,volume=${gain}dB$post,apad=pad_dur=0.4,ebur128=peak=true:framelog=verbose" -f null - 2>&1 | Out-String
     $actual=[regex]::Match($stats,'I:\s+([-\d.]+) LUFS').Groups[1].Value
     if(!$actual){throw "Meter failed for $name"}
     $gain=[math]::Min(20,$gain+$target-[double]$actual)
   }
 }
 $guard=$name.StartsWith('Guard_')
 $render=if($guard){"Logs/$name-body.wav"}else{$path}
 ffmpeg -loglevel error -y -i $f.FullName -af "aformat=channel_layouts=$(if($bed){'stereo'}else{'mono'}),$filter,volume=${gain}dB$post" -ar 44100 -ac $channels -c:a pcm_s16le $render
 if($LASTEXITCODE){throw $name}
 if($guard){
   # Bake a short, pitched metal transient into the guard take so a block
   # stays a single positioned voice even when several enemies strike.
   $i=[int]$name.Split('_')[-1]
   if($name.StartsWith('Guard_Block_')){
     $tone=0.58; $body=1.1; $rate=31000+1250*$i; $ring='03'
   }else{
     $tone=0.5; $body=0.86; $rate=41000+1250*$i; $ring='01'
   }
   $layers="[0:a]volume=$body,afade=t=out:st=0.2:d=0.26[b];[1:a]aformat=channel_layouts=mono,aresample=44100,asetrate=$rate,aresample=44100,volume=$tone,adelay=12,afade=t=out:st=0.17:d=0.3[r];[b][r]amix=inputs=2:normalize=0,alimiter=limit=0.76:attack=2:release=35:level=false:latency=true,atrim=end=0.5[out]"
   ffmpeg -v error -y -i $render -i "Assets/Audio/SoundFiles/combat/sword_impact_stone_$ring.wav" -filter_complex $layers -map '[out]' $path
   if($LASTEXITCODE){throw $name}
 }
 "$name,$lu,$peak,$gain" | Add-Content Logs/SoundLevels.csv
}
