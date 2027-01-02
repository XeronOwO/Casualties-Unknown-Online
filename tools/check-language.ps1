# Committed content is English: fails on non-English WORDING in the STAGED diff, in every language.
#
# The rule is "English prose", not "no Chinese": German, French, Spanish, Russian, Japanese and Chinese are the same
# defect. The mechanical check is therefore "no non-ASCII LETTER" — an umlaut, an accent, a CJK ideograph and a Cyrillic
# letter are all Unicode letters, while the typography English prose legitimately carries (em dash, ellipsis, curly
# quotes, arrows, check marks, the minus sign) is punctuation or a symbol and is left alone. That keeps the check
# language-agnostic and precise: a Chinese sentence carries letters even when its punctuation is full width.
#
# Why a pre-commit check and not a gate: the rule's reach is "whatever this change ADDS", and a repository-wide scan
# cannot express that — `docs/zh/` is a legitimate Chinese block, `zh.json` is the Chinese half of every player-facing
# string, the pinyin dictionary is CJK by definition, and a fixture that tests non-English handling must contain it.
# A gate over paths would either miss a new ticket or fail on those, so the check reads what is about to be
# committed, exactly like RepositoryGateTests does for machine paths.
#
# Usage:  powershell -ExecutionPolicy Bypass -File tools/check-language.ps1
#         powershell -ExecutionPolicy Bypass -File tools/check-language.ps1 -WorkingTree   # uncommitted files instead
# Exit:   0 = clean, 1 = non-English wording outside the exemptions (file:line printed).
param(
	[switch]$WorkingTree
)

$ErrorActionPreference = 'Stop'
$repo = Split-Path -Parent $PSScriptRoot
Push-Location $repo
try {
	# The exemptions, by path: the Chinese human block, the Chinese catalogue, the pinyin dictionary, and the fixtures
	# whose whole purpose is non-English text.
	$exempt = @(
		'^docs/zh/'
		, '^README\.zh\.md$'
		, '^tools/player-install(-complete)?\.zh-CN\.txt$'
		, '^tools/player-package\.zh-CN\.json$'
		, '/zh\.json$'
		, '^src/PinyinSearch\.Core/Search/pinyin_data\.txt$'
		, '^docs/standard/terminology\.txt$'
		, '^tests/CasualtiesUnknownOnline\.Tests/PinyinSearch/'
		, '^tests/CasualtiesUnknownOnline\.Tests/Session/LocalFavouriteMarksTests\.cs$'
		, '^tests/CasualtiesUnknownOnline\.Tests/Localization/'
		, '^tests/CasualtiesUnknownOnline\.Tests/Content/'
		, '^tests/CasualtiesUnknownOnline\.Tests/Mods/'
		, '^tests/CasualtiesUnknownOnline\.Tests/Persistence/'
		, '^tests/CasualtiesUnknownOnline\.NormativeGates\.Tests/LocalizationCatalogueGateTests\.cs$'
		, '^tests/CasualtiesUnknownOnline\.NormativeGates\.Tests/TextEncodingGateTests\.cs$'
		, '^src/CasualtiesUnknownOnline\.Plugin/OnlineUiPreferencesDrawer\.cs$'
	)

	# A character is a violation when it is a non-ASCII LETTER: that is what every written language is made of, and it is
	# what no English prose needs. Symbols, arrows, dashes, quotes and check marks pass.
	function Test-NonEnglishLetter([char]$c) {
		return ([int]$c -gt 0x7F) -and [char]::IsLetter($c)
	}

	$scope = if ($WorkingTree) { 'HEAD' } else { '--cached' }
	$changes = @(git -c core.quotePath=false diff $scope --name-status --find-renames --diff-filter=ACMR)
	if ($LASTEXITCODE) { throw 'Cannot list changed files.' }
	# A pathspec with only the destination makes Git show every line as newly written.
	$renamed = @{}
	$files = @(foreach ($change in $changes) {
		$parts = $change.Split("`t")
		if ($parts[0].StartsWith('R')) { $renamed[$parts[2]] = $parts[1] }
		$parts[-1]
	})
	$untracked = @()
	if ($WorkingTree) {
		$untracked = @(git -c core.quotePath=false ls-files --others --exclude-standard)
		if ($LASTEXITCODE) { throw 'Cannot list untracked files.' }
	}

	$bad = @()
	foreach ($file in ($files + $untracked)) {
		if (-not $file) { continue }
		$skip = $false
		foreach ($pattern in $exempt) {
			if ($file -match $pattern) { $skip = $true; break }
		}

		if ($skip) { continue }
		if ($file -match '\.(png|jpg|jpeg|gif|ico|dll|pdb|zip|7z)$') { continue }

		# Read the exact index or worktree change, not unchanged lines or unrelated unstaged edits.
		$isNew = $file -in $untracked
		if ($isNew) {
			$lines = [IO.File]::ReadAllLines((Resolve-Path -LiteralPath $file), [Text.Encoding]::UTF8)
		} else {
			$paths = @($file)
			if ($renamed.ContainsKey($file)) { $paths += $renamed[$file] }
			$lines = git --literal-pathspecs diff $scope --find-renames --no-color --no-ext-diff --unified=0 -- @paths
			if ($LASTEXITCODE) { throw "Cannot read the diff for $file" }
		}
		$number = if ($isNew) { 0 } else { -1 }
		foreach ($line in $lines) {
			if (-not $isNew) {
				if ($line -match '^@@ -\d+(?:,\d+)? \+(\d+)(?:,\d+)? @@') {
					$number = [int]$Matches[1] - 1
					continue
				}
				if ($number -lt 0 -or -not $line.StartsWith('+')) { continue }
				$line = $line.Substring(1)
			}
			$number++
			$offending = $false
			foreach ($c in $line.ToCharArray()) {
				if (Test-NonEnglishLetter $c) { $offending = $true; break }
			}

			if ($offending) {
				$bad += "${file}:$($number): $($line.Trim())"
			}
		}
	}

	if ($bad.Count -gt 0) {
		Write-Host "Committed content is English: $($bad.Count) line(s) carry non-English wording outside the exemptions."
		Write-Host 'Quote a report in translation (marked as a translation), or move the text into docs/zh/.'
		$bad | Select-Object -First 40 | ForEach-Object { Write-Host "  $_" }
		exit 1
	}

	Write-Host 'check-language: clean (English wording outside the documented exemptions).'
	exit 0
}
finally {
	Pop-Location
}
