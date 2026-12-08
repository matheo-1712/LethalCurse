# LethalCurse

Mod Lethal Company (BepInEx 5) qui inflige des malédictions aléatoires aux joueurs, et parfois des bénédictions.

## Compiler

Prérequis : [.NET SDK 8](https://dotnet.microsoft.com/download).

```
dotnet build LethalCurse/LethalCurse.csproj -c Release
```

La DLL se trouve dans `LethalCurse/bin/Release/netstandard2.1/LethalCurse.dll`.
Copie-la dans `BepInEx/plugins/` de ton profil (r2modman / Gale) pour tester.

Les références du jeu viennent du paquet NuGet `LethalCompany.GameLibs.Steam` : pas besoin de copier les DLL du jeu.
