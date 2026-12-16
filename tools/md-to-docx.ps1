#requires -Version 5.1
<#
    Конвертер markdown → docx для документов проекта.

    Генерирует титульный лист по образцу кафедры (министерство,
    университет, вид документа, тема, исполнитель, руководитель, год),
    затем тело документа: Times New Roman 14 pt, полуторный интервал,
    отступ первой строки 1,25 см, выравнивание по ширине, таблицы
    с границами, нумерация страниц (титул без номера).

    Поддерживает: заголовки #..####, абзацы, списки, таблицы,
    код-блоки, инлайн **жирный**, `код`, *курсив*.

    Пример:
      .\tools\md-to-docx.ps1 -In docs\tz.md -Out docs\tz.docx -Kind tz `
        -Topic '«Копилка» — настольное приложение учёта личных финансов' `
        -Group '2407Г2' -Student 'Лаптева Ксения Анатольевна' `
        -Supervisor 'Банников Владислав Сергеевич' -Year 2026
#>
param(
    [Parameter(Mandatory)] [string] $In,
    [Parameter(Mandatory)] [string] $Out,
    [ValidateSet('tz', 'report', 'none')] [string] $Kind = 'none',
    [string] $Topic = '',
    [string] $Group = '',
    [string[]] $StudentNames = @(),
    [string] $StudentWord = 'студент',
    [string] $DoneWord = 'Выполнил',
    [string] $Supervisor = '',
    [string] $Year = '2026',
    [string] $Discipline = '«Разработка программных модулей»'
)

$ErrorActionPreference = 'Stop'

# ---------- базовые помощники ----------

function Esc([string] $s) {
    $s.Replace('&', '&amp;').Replace('<', '&lt;').Replace('>', '&gt;')
}

function RPr {
    param(
        [int] $Size = 28,          # half-points: 28 = 14 pt
        [bool] $Bold = $false,
        [bool] $Italic = $false,
        [bool] $Mono = $false
    )
    $fonts = if ($Mono) {
        '<w:rFonts w:ascii="Consolas" w:hAnsi="Consolas" w:cs="Consolas"/>'
    } else {
        '<w:rFonts w:ascii="Times New Roman" w:hAnsi="Times New Roman" w:cs="Times New Roman"/>'
    }
    $x = $fonts
    if ($Bold) { $x += '<w:b/>' }
    if ($Italic) { $x += '<w:i/>' }
    $x += "<w:sz w:val=`"$Size`"/><w:szCs w:val=`"$Size`"/>"
    "<w:rPr>$x</w:rPr>"
}

# Инлайн-разметка → runs
function Runs {
    param([string] $Text, [int] $Size = 28, [bool] $Mono = $false)
    $pattern = '(\*\*[^*]+\*\*|`[^`]+`|\*[^*]+\*)'
    $parts = [regex]::Split($Text, $pattern)
    $sb = [System.Text.StringBuilder]::new()
    foreach ($p in $parts) {
        if ([string]::IsNullOrEmpty($p)) { continue }
        $bold = $false; $mono = $Mono; $italic = $false; $s = $p
        if ($p -match '^\*\*(.+)\*\*$') { $bold = $true; $s = $Matches[1] }
        elseif ($p -match '^`(.+)`$') { $mono = $true; $s = $Matches[1] }
        elseif ($p -match '^\*(.+)\*$') { $italic = $true; $s = $Matches[1] }
        $rpr = RPr -Size $Size -Bold $bold -Italic $italic -Mono $mono
        [void]$sb.Append("<w:r>$rpr<w:t xml:space=`"preserve`">$(Esc $s)</w:t></w:r>")
    }
    $sb.ToString()
}

function P {
    param(
        [string] $Text = '',
        [ValidateSet('both', 'left', 'center', 'right')] [string] $Align = 'both',
        [int] $Size = 28,
        [bool] $Bold = $false,
        [bool] $Italic = $false,
        [bool] $Mono = $false,
        [int] $FirstLine = 709,     # 1,25 см
        [int] $After = 0,
        [int] $Line = 360           # полуторный
    )
    $ind = if ($FirstLine -gt 0) { "<w:ind w:firstLine=`"$FirstLine`"/>" } else { '' }
    $pPr = "<w:pPr><w:spacing w:before=`"0`" w:after=`"$After`" w:line=`"$Line`" w:lineRule=`"auto`"/>$ind<w:jc w:val=`"$Align`"/></w:pPr>"
    $runs = if ([string]::IsNullOrEmpty($Text)) { '' } else { Runs -Text $Text -Size $Size -Mono $Mono }
    # Жирность/курсив абзаца целиком задаются через runs, если текст непустой
    if ($Text -and ($Bold -or $Italic)) {
        $rpr = RPr -Size $Size -Bold $Bold -Italic $Italic -Mono $Mono
        $runs = "<w:r>$rpr<w:t xml:space=`"preserve`">$(Esc $Text)</w:t></w:r>"
    }
    "<w:p>$pPr$runs</w:p>"
}

function PageBreak {
    '<w:p><w:r><w:br w:type="page"/></w:r></w:p>'
}

# ---------- титульный лист ----------

function TitlePage {
    param(
        [string] $Kind, [string] $Topic, [string] $Group,
        [string[]] $StudentNames, [string] $Supervisor, [string] $Year,
        [string] $Discipline, [string] $StudentWord = 'студент',
        [string] $DoneWord = 'Выполнил'
    )

    $kindTitle = switch ($Kind) {
        'tz' { 'ТЕХНИЧЕСКОЕ ЗАДАНИЕ' }
        'report' { 'ПОЯСНИТЕЛЬНАЯ ЗАПИСКА' }
        default { '' }
    }
    $kindSub = switch ($Kind) {
        'tz' { 'на курсовой проект по дисциплине' }
        'report' { 'к курсовому проекту по дисциплине' }
        default { '' }
    }

    $sb = [System.Text.StringBuilder]::new()
    $add = { param($xml) [void]$sb.Append($xml) }

    & $add (P -Text 'Министерство науки и высшего образования Российской Федерации' -Align center -Size 24 -FirstLine 0)
    & $add (P -Text 'Федеральное государственное автономное образовательное учреждение' -Align center -Size 24 -FirstLine 0)
    & $add (P -Text 'высшего образования' -Align center -Size 24 -FirstLine 0)
    & $add (P -Text '«Новосибирский национальный исследовательский государственный' -Align center -Size 24 -FirstLine 0)
    & $add (P -Text 'университет»' -Align center -Size 24 -FirstLine 0)
    & $add (P -Text '' -FirstLine 0)
    & $add (P -Text '' -FirstLine 0)

    if ($kindTitle) {
        & $add (P -Text $kindTitle -Align center -Size 32 -Bold $true -FirstLine 0 -After 120)
        & $add (P -Text $kindSub -Align center -Size 28 -FirstLine 0)
        & $add (P -Text $Discipline -Align center -Size 28 -FirstLine 0)
        & $add (P -Text '' -FirstLine 0)
        & $add (P -Text ("Тема: " + $Topic) -Align center -Size 28 -Bold $true -FirstLine 0 -After 120)
    }

    & $add (P -Text '' -FirstLine 0)
    & $add (P -Text '' -FirstLine 0)
    & $add (P -Text '' -FirstLine 0)
    & $add (P -Text '' -FirstLine 0)
    & $add (P -Text '' -FirstLine 0)

    & $add (P -Text ($DoneWord + ':') -Align right -Size 24 -FirstLine 0)
    & $add (P -Text ($StudentWord + ' группы ' + $Group + ':') -Align right -Size 24 -FirstLine 0)
    foreach ($studentName in $StudentNames) {
        & $add (P -Text $studentName -Align right -Size 24 -FirstLine 0)
    }
    & $add (P -Text '' -FirstLine 0)
    & $add (P -Text 'Руководитель:' -Align right -Size 24 -FirstLine 0)
    & $add (P -Text $Supervisor -Align right -Size 24 -FirstLine 0)

    & $add (P -Text '' -FirstLine 0)
    & $add (P -Text '' -FirstLine 0)
    & $add (P -Text '' -FirstLine 0)
    & $add (P -Text '' -FirstLine 0)
    & $add (P -Text '' -FirstLine 0)
    & $add (P -Text '' -FirstLine 0)
    & $add (P -Text '' -FirstLine 0)
    & $add (P -Text '' -FirstLine 0)
    & $add (P -Text $Year -Align center -Size 24 -FirstLine 0)

    & $add (PageBreak)
    $sb.ToString()
}

# ---------- чтение markdown ----------

# Явно UTF-8: Get-Content в PowerShell 5.1 читает ANSI (CP1251)
# и превращает кириллицу в мохибейк.
# Абсолютные пути: Set-Location в PowerShell не меняет Environment.CurrentDirectory,
# а ZipFile.Open использует именно его.
$InPath = (Resolve-Path -LiteralPath $In).Path
$OutPath = if ([System.IO.Path]::IsPathRooted($Out)) { $Out } else { Join-Path (Get-Location).Path $Out }

$lines = [System.IO.File]::ReadAllLines(
    $InPath,
    [System.Text.Encoding]::UTF8)

# Тело начинается после первой строки-разделителя: шапка markdown
# заменяется титульным листом, когда он генерируется.
$start = 0
if ($Kind -ne 'none') {
    for ($k = 0; $k -lt $lines.Count; $k++) {
        if ($lines[$k].Trim() -eq '---') { $start = $k + 1; break }
    }
}

$body = [System.Text.StringBuilder]::new()
if ($Kind -ne 'none') {
    [void]$body.Append((TitlePage -Kind $Kind -Topic $Topic -Group $Group `
        -StudentNames $StudentNames -Supervisor $Supervisor -Year $Year -Discipline $Discipline `
        -StudentWord $StudentWord -DoneWord $DoneWord))
}

$i = $start
$inCode = $false

while ($i -lt $lines.Count) {
    $line = $lines[$i]

    if ($line -match '^```') { $inCode = -not $inCode; $i++; continue }

    if ($inCode) {
        [void]$body.Append((P -Text $line -Align left -Size 20 -Mono $true -FirstLine 0 -Line 240))
        $i++
        continue
    }

    if ([string]::IsNullOrWhiteSpace($line)) { $i++; continue }

    # Таблица
    if ($line -match '^\|' -and $i + 1 -lt $lines.Count -and $lines[$i + 1] -match '^\|[\s\-:|]+\|$') {
        $rows = @()
        while ($i -lt $lines.Count -and $lines[$i] -match '^\|') {
            if ($lines[$i] -notmatch '^\|[\s\-:|]+\|$') {
                $cells = $lines[$i].Trim().Trim('|').Split('|') | ForEach-Object { $_.Trim() }
                $rows += , $cells
            }
            $i++
        }
        $tbl = [System.Text.StringBuilder]::new()
        [void]$tbl.Append('<w:tbl><w:tblPr><w:tblStyle w:val="TableGrid"/><w:tblW w:w="5000" w:type="pct"/><w:tblLayout w:type="autofit"/><w:tblBorders><w:top w:val="single" w:sz="4" w:color="000000"/><w:left w:val="single" w:sz="4" w:color="000000"/><w:bottom w:val="single" w:sz="4" w:color="000000"/><w:right w:val="single" w:sz="4" w:color="000000"/><w:insideH w:val="single" w:sz="4" w:color="000000"/><w:insideV w:val="single" w:sz="4" w:color="000000"/></w:tblBorders><w:tblCellMar><w:left w:w="108" w:type="dxa"/><w:right w:w="108" w:type="dxa"/></w:tblCellMar></w:tblPr>')
        foreach ($r in $rows) {
            [void]$tbl.Append('<w:tr>')
            foreach ($c in $r) {
                [void]$tbl.Append('<w:tc><w:tcPr><w:tcW w:w="0" w:type="auto"/><w:vAlign w:val="center"/></w:tcPr>')
                [void]$tbl.Append((P -Text $c -Align left -Size 24 -FirstLine 0 -Line 240))
                [void]$tbl.Append('</w:tc>')
            }
            [void]$tbl.Append('</w:tr>')
        }
        [void]$tbl.Append('</w:tbl>')
        [void]$body.Append($tbl.ToString())
        [void]$body.Append((P -Text '' -FirstLine 0))
        continue
    }

    if ($line -match '^(#{1,4})\s+(.+)$') {
        $level = $Matches[1].Length
        $text = $Matches[2]
        switch ($level) {
            1 { [void]$body.Append((P -Text $text -Align center -Size 32 -Bold $true -FirstLine 0 -After 120)) }
            2 { [void]$body.Append((P -Text $text -Align left -Size 28 -Bold $true -FirstLine 709 -After 60)) }
            3 { [void]$body.Append((P -Text $text -Align left -Size 28 -Bold $true -FirstLine 709 -After 60)) }
            default { [void]$body.Append((P -Text $text -Align left -Size 28 -Italic $true -FirstLine 709 -After 60)) }
        }
        $i++
        continue
    }

    if ($line -match '^(\s*)[-*]\s+(.+)$') {
        $indent = if ($Matches[1].Length -ge 2) { 1418 } else { 709 }
        $text = $Matches[2]
        $pPr = "<w:pPr><w:spacing w:before=`"0`" w:after=`"0`" w:line=`"360`" w:lineRule=`"auto`"/><w:ind w:left=`"$indent`" w:hanging=`"425`"/><w:jc w:val=`"both`"/></w:pPr>"
        [void]$body.Append("<w:p>$pPr$(Runs -Text ('– ' + $text) -Size 28)</w:p>")
        $i++
        continue
    }

    if ($line -match '^(\s*)(\d+)\.\s+(.+)$') {
        $num = $Matches[2]
        $text = $Matches[3]
        $pPr = "<w:pPr><w:spacing w:before=`"0`" w:after=`"0`" w:line=`"360`" w:lineRule=`"auto`"/><w:ind w:left=`"709`" w:hanging=`"425`"/><w:jc w:val=`"both`"/></w:pPr>"
        [void]$body.Append("<w:p>$pPr$(Runs -Text ($num + '. ' + $text) -Size 28)</w:p>")
        $i++
        continue
    }

    if ($line -match '^---+$') { $i++; continue }

    [void]$body.Append((P -Text $line))
    $i++
}

# ---------- пакет docx ----------

$documentXml = @"
<?xml version="1.0" encoding="UTF-8" standalone="yes"?>
<w:document xmlns:w="http://schemas.openxmlformats.org/wordprocessingml/2006/main" xmlns:r="http://schemas.openxmlformats.org/officeDocument/2006/relationships">
<w:body>
$($body.ToString())
<w:sectPr>
<w:footerReference w:type="default" r:id="rId2"/>
<w:footerReference w:type="first" r:id="rId3"/>
<w:titlePg/>
<w:pgSz w:w="11906" w:h="16838"/>
<w:pgMar w:top="1134" w:right="851" w:bottom="1134" w:left="1701" w:header="708" w:footer="708" w:gutter="0"/>
</w:sectPr>
</w:body>
</w:document>
"@

$stylesXml = @"
<?xml version="1.0" encoding="UTF-8" standalone="yes"?>
<w:styles xmlns:w="http://schemas.openxmlformats.org/wordprocessingml/2006/main">
<w:docDefaults><w:rPrDefault><w:rPr><w:rFonts w:ascii="Times New Roman" w:hAnsi="Times New Roman" w:cs="Times New Roman"/><w:sz w:val="28"/><w:szCs w:val="28"/></w:rPr></w:rPrDefault>
<w:pPrDefault><w:pPr><w:spacing w:after="0" w:line="360" w:lineRule="auto"/><w:jc w:val="both"/></w:pPr></w:pPrDefault></w:docDefaults>
<w:style w:type="paragraph" w:default="1" w:styleId="Normal"><w:name w:val="Normal"/><w:qFormat/></w:style>
<w:style w:type="table" w:styleId="TableGrid"><w:name w:val="Table Grid"/><w:tblPr><w:tblBorders><w:top w:val="single" w:sz="4"/><w:left w:val="single" w:sz="4"/><w:bottom w:val="single" w:sz="4"/><w:right w:val="single" w:sz="4"/><w:insideH w:val="single" w:sz="4"/><w:insideV w:val="single" w:sz="4"/></w:tblBorders></w:tblPr></w:style>
</w:styles>
"@

$footerPageXml = @"
<?xml version="1.0" encoding="UTF-8" standalone="yes"?>
<w:ftr xmlns:w="http://schemas.openxmlformats.org/wordprocessingml/2006/main">
<w:p><w:pPr><w:spacing w:after="0"/><w:jc w:val="center"/></w:pPr>
<w:r><w:rPr><w:rFonts w:ascii="Times New Roman" w:hAnsi="Times New Roman"/><w:sz w:val="24"/></w:rPr><w:fldChar w:fldCharType="begin"/></w:r>
<w:r><w:rPr><w:rFonts w:ascii="Times New Roman" w:hAnsi="Times New Roman"/><w:sz w:val="24"/></w:rPr><w:instrText xml:space="preserve"> PAGE </w:instrText></w:r>
<w:r><w:rPr><w:rFonts w:ascii="Times New Roman" w:hAnsi="Times New Roman"/><w:sz w:val="24"/></w:rPr><w:fldChar w:fldCharType="separate"/></w:r>
<w:r><w:rPr><w:rFonts w:ascii="Times New Roman" w:hAnsi="Times New Roman"/><w:sz w:val="24"/></w:rPr><w:t>2</w:t></w:r>
<w:r><w:rPr><w:rFonts w:ascii="Times New Roman" w:hAnsi="Times New Roman"/><w:sz w:val="24"/></w:rPr><w:fldChar w:fldCharType="end"/></w:r>
</w:p></w:ftr>
"@

$footerEmptyXml = @"
<?xml version="1.0" encoding="UTF-8" standalone="yes"?>
<w:ftr xmlns:w="http://schemas.openxmlformats.org/wordprocessingml/2006/main">
<w:p><w:pPr><w:spacing w:after="0"/></w:pPr></w:p>
</w:ftr>
"@

$contentTypes = @"
<?xml version="1.0" encoding="UTF-8" standalone="yes"?>
<Types xmlns="http://schemas.openxmlformats.org/package/2006/content-types">
<Default Extension="rels" ContentType="application/vnd.openxmlformats-package.relationships+xml"/>
<Default Extension="xml" ContentType="application/xml"/>
<Override PartName="/word/document.xml" ContentType="application/vnd.openxmlformats-officedocument.wordprocessingml.document.main+xml"/>
<Override PartName="/word/styles.xml" ContentType="application/vnd.openxmlformats-officedocument.wordprocessingml.styles+xml"/>
<Override PartName="/word/footer1.xml" ContentType="application/vnd.openxmlformats-officedocument.wordprocessingml.footer+xml"/>
<Override PartName="/word/footer2.xml" ContentType="application/vnd.openxmlformats-officedocument.wordprocessingml.footer+xml"/>
</Types>
"@

$rels = @"
<?xml version="1.0" encoding="UTF-8" standalone="yes"?>
<Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships">
<Relationship Id="rId1" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument" Target="word/document.xml"/>
</Relationships>
"@

$docRels = @"
<?xml version="1.0" encoding="UTF-8" standalone="yes"?>
<Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships">
<Relationship Id="rId1" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/styles" Target="styles.xml"/>
<Relationship Id="rId2" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/footer" Target="footer1.xml"/>
<Relationship Id="rId3" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/footer" Target="footer2.xml"/>
</Relationships>
"@

foreach ($pair in @(
        @('document', $documentXml), @('styles', $stylesXml),
        @('footer1', $footerPageXml), @('footer2', $footerEmptyXml),
        @('content-types', $contentTypes), @('rels', $rels), @('doc-rels', $docRels))) {
    $d = [System.Xml.XmlDocument]::new()
    $d.LoadXml($pair[1])
}

Add-Type -AssemblyName System.IO.Compression
Add-Type -AssemblyName System.IO.Compression.FileSystem

if (Test-Path $OutPath) { Remove-Item $OutPath -Force }
$zip = [System.IO.Compression.ZipFile]::Open($OutPath, [System.IO.Compression.ZipArchiveMode]::Create)
try {
    $entries = @(
        @('[Content_Types].xml', $contentTypes),
        @('_rels/.rels', $rels),
        @('word/document.xml', $documentXml),
        @('word/styles.xml', $stylesXml),
        @('word/footer1.xml', $footerPageXml),
        @('word/footer2.xml', $footerEmptyXml),
        @('word/_rels/document.xml.rels', $docRels)
    )
    foreach ($e in $entries) {
        $entry = $zip.CreateEntry($e[0], [System.IO.Compression.CompressionLevel]::Optimal)
        $stream = $entry.Open()
        $writer = [System.IO.StreamWriter]::new($stream, [System.Text.UTF8Encoding]::new($false))
        $writer.Write($e[1])
        $writer.Dispose()
    }
}
finally { $zip.Dispose() }

Write-Output "готово: $OutPath ($((Get-Item $OutPath).Length) байт)"