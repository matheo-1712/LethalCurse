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

## Tester en jeu

1. Télécharge la DLL : onglet **Actions** du dépôt, dernière exécution de **Build**, artefact `LethalCurse`.
2. Dans r2modman ou Gale, crée un profil avec **BepInExPack**, puis ouvre le dossier du profil
   (*Settings > Browse profile folder*) et copie `LethalCurse.dll` dans `BepInEx/plugins/`.
3. Lance le jeu en modé, héberge une partie (seul ou avec des amis qui ont la même DLL).
4. Appuie sur **F8** (hôte uniquement) pour t'appliquer un effet au hasard, ou atterris sur une lune
   pour voir le déclenchement normal.
5. La config se trouve dans `BepInEx/config/com.matheo1712.lethalcurse.cfg` après le premier lancement.

## Réglages

| Section | Clé | Défaut | Rôle |
|---|---|---|---|
| Déclenchement | Mode | OnePlayerPerDay | `RandomDuringRound`, `OnePlayerPerDay` ou `AllPlayersOnLanding` |
| Déclenchement | ChanceBenediction | 0.25 | Probabilité d'une bénédiction au lieu d'une malédiction |
| Déclenchement | IntervalleMin / IntervalleMax | 60 / 180 | Délai entre deux tirages en mode `RandomDuringRound` (s) |
| Effets | Duree | 120 | Durée d'un effet (s), 0 = jusqu'au départ du vaisseau |
| Malédictions / Bénédictions | (un par effet) | true | Active ou désactive chaque effet |
| Debug | Active / Touche | true / F8 | Touche de test pour l'hôte |
