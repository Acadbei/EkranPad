# Sensor tuzatuvchi rejimini yoqadi yoki o'chiradi.
#   -Mode on  : Windows'ning o'z tegishini o'chiradi (TouchGate=0) - EkranPad tegishlarni to'g'ri joyga yuboradi
#   -Mode off : asliga qaytaradi (TouchGate=1)
# Ikkalasi ham kompyuter qayta yuklangach kuchga kiradi.
param([ValidateSet('on', 'off')][string]$Mode = 'off')
$val = if ($Mode -eq 'on') { 0 } else { 1 }
Set-ItemProperty 'HKLM:\SOFTWARE\Microsoft\Wisp\Touch' -Name TouchGate -Value $val -Type DWord
Add-Type -AssemblyName PresentationFramework
$msg = if ($Mode -eq 'on') { "Sensor tuzatish yoqildi. Kuchga kirishi uchun kompyuter qayta yuklanishi kerak.`n`nAgar keyin sensor ishlamasa, ish stolidagi 'Sensorni asliga qaytarish' yorlig'ini sichqoncha bilan bosing.`n`nHozir qayta yuklaysizmi?" } else { "Sensor asliga qaytarildi. Kuchga kirishi uchun kompyuter qayta yuklanishi kerak.`n`nHozir qayta yuklaysizmi?" }
$r = [System.Windows.MessageBox]::Show($msg, 'EkranPad - sensor', 'YesNo', 'Question')
if ($r -eq 'Yes') { Restart-Computer -Force }
