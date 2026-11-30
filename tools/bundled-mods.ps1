@(
    @{
        Project = 'ModExample'
        Folder = 'CuoExample'
        Deploy = $true
        Release = $false
        Assemblies = @('CasualtiesUnknownOnline.ModExample.dll')
    }
    @{
        Project = 'RecursiveCrafting'
        Folder = 'RecursiveCrafting'
        Deploy = $true
        Release = $true
        Assemblies = @('CasualtiesUnknownOnline.RecursiveCrafting.dll', 'CasualtiesUnknownOnline.RecursiveCrafting.Core.dll')
    }
    @{
        Project = 'PinyinSearch'
        Folder = 'PinyinSearch'
        Deploy = $false
        Release = $true
        Assemblies = @('CasualtiesUnknownOnline.PinyinSearch.dll', 'CasualtiesUnknownOnline.PinyinSearch.Core.dll')
    }
    @{
        Project = 'Music'
        Folder = 'MusicShare'
        Deploy = $true
        Release = $true
        Assemblies = @('CasualtiesUnknownOnline.Music.dll', 'CasualtiesUnknownOnline.BulkTransfer.Core.dll')
    }
)
