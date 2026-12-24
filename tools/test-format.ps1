# Run when changing C# formatting policy. Exercise the installed formatter without editing the checkout.
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'scratch.ps1')

Invoke-CuoScratch 'format' {
    param($dir)
    Copy-Item -LiteralPath (Join-Path $PSScriptRoot '../.editorconfig') -Destination $dir
    $project = Join-Path $dir 'Layout.csproj'
    $source = Join-Path $dir 'Layout.cs'
    [IO.File]::WriteAllText($project, @'
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <TargetFramework>net10.0</TargetFramework>
    <EnforceCodeStyleInBuild>true</EnforceCodeStyleInBuild>
  </PropertyGroup>
</Project>
'@)
    $expected = @'
namespace Layout;

public sealed class Item
{
	public int Id { get; set; }
	public int Count { get; set; }
	public bool Empty => Count == 0;

	public int Value
	{
		get
		{
			return Count;
		}
		set
		{
			Count = value;
		}
	}

	public int GetId()
	{
		return Id;
	}

	public void Reset()
	{
		Count = 0;
	}

	public sealed class Label
	{
		public string Text { get; }

		public Label(string text)
		{
			Text = text;
		}
	}

	public int Change(int value)
	{
		switch (value)
		{
			case 1:
				return 2;
			default:
				return 0;
		}
	}

	public int[] Values()
	{
		return new[]
		{
			Id,
			Count,
		};
	}

	public Item Copy(bool empty)
	{
		if (empty)
		{
			return new Item();
		}

		return new Item
		{
			Id = Id,
			Count = Count,
		};
	}
}
'@
    $expected = $expected.ReplaceLineEndings("`r`n") + "`r`n"
    $inputCode = $expected.Replace("`t`t{`r`n`t`t`treturn new Item();`r`n`t`t}", "`t`t`treturn new Item();")
    if ($inputCode -ceq $expected) { throw 'The test input must contain an unbraced branch.' }
    [IO.File]::WriteAllText($source, "using System;`r`n`r`n" + $inputCode)
    dotnet format $project
    if ($LASTEXITCODE) { throw "dotnet format failed with exit code $LASTEXITCODE" }
    $actual = [IO.File]::ReadAllText($source)
    if ($actual -cne $expected) {
        Compare-Object ($expected -split '\r?\n') ($actual -split '\r?\n') -SyncWindow 3 | Out-String | Write-Output
        throw 'Expected braces and multiline bodies to survive formatting, missing braces to be added and the unused import removed.'
    }
    Write-Output 'C# formatting regression passed.'
}
