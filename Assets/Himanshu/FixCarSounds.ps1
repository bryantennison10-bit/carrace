# FixCarSounds.ps1
# Yeh script sab car prefabs mein:
# 1. MedLayer ki sound clips ko LowLayer mein copy karta hai
# 2. MedLayer ki BaseVolume ko 0 kar deta hai

$prefabDir = "D:\GAME WORK\A Live projects\ICR_22Jan_V1\Assets\ACC_Multiplayer\Prefabs\Cars\Resources_moved"
$carSoundControllerGuid = "45d2fcf7f8ba489478b6f4476783d018"

$prefabFiles = Get-ChildItem -Path $prefabDir -Filter "*.prefab" | Where-Object { $_.Name -notlike "*.meta" }

Write-Host "Found $($prefabFiles.Count) car prefabs`n"

$updated = 0
$skipped = 0

foreach ($file in $prefabFiles) {
    Write-Host "Processing: $($file.Name)"
    
    $content = Get-Content -Path $file.FullName -Raw -Encoding UTF8
    
    # Check if CarSoundController exists
    if ($content -notmatch $carSoundControllerGuid) {
        Write-Host "  [SKIP] No CarSoundController found"
        $skipped++
        continue
    }
    
    # Find the CarSoundController block.
    # LowLayer can be empty ({fileID: 0}), so match the full clip reference instead of requiring guid/type.
    $blockPattern = '(?s)(m_Script: \{fileID: 11500000, guid: 45d2fcf7f8ba489478b6f4476783d018.*?LowLayer:\s+OnClip: )(\{fileID: [^}]+\})(\s+OffClip: )(\{fileID: [^}]+\})(.*?BaseVolume: [\d.]+\s+MedLayer:\s+OnClip: )(\{fileID: [^}]+\})(\s+OffClip: )(\{fileID: [^}]+\})(.*?BaseVolume: )([\d.]+)'
    
    if ($content -match $blockPattern) {
        $lowOnClip  = $matches[2]
        $lowOffClip = $matches[4]
        $medOnClip  = $matches[6]
        $medOffClip = $matches[8]
        $medVolume  = $matches[10]
        
        Write-Host "  LowLayer OnClip: $lowOnClip (will be replaced)"
        Write-Host "  MedLayer OnClip: $medOnClip (source)"
        Write-Host "  MedLayer Volume: $medVolume (will be set to 0)"
        
        $replacement = '${1}' + $medOnClip + '${3}' + $medOffClip + '${5}' + $medOnClip + '${7}' + $medOffClip + '${9}0'
        $newContent = [regex]::Replace($content, $blockPattern, $replacement, 1)
        
        if ($newContent -eq $content) {
            Write-Host "  [INFO] No changes needed (already correct)"
            $skipped++
        } else {
            # Backup original
            Copy-Item -Path $file.FullName -Destination ($file.FullName + ".bak") -Force
            
            # Write updated content
            [System.IO.File]::WriteAllText($file.FullName, $newContent, [System.Text.Encoding]::UTF8)
            Write-Host "  [OK] Updated successfully!"
            $updated++
        }
    } else {
        Write-Host "  [WARN] Could not match LowLayer/MedLayer pattern"
        $skipped++
    }
    Write-Host ""
}

Write-Host "=========================================="
Write-Host "Done! Updated: $updated | Skipped: $skipped | Total: $($prefabFiles.Count)"
Write-Host ""
Write-Host "Backup files (.bak) created for all modified prefabs."
Write-Host "To restore: rename .bak files back to .prefab"
