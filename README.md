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

## Tes propres pubs

La malédiction **Spam de pubs** affiche les images du dossier `Pubs`, à côté de `LethalCurse.dll`
(`BepInEx/plugins/LethalCurse/Pubs/`). Mets-y des PNG ou JPG de n'importe quelle taille : chaque pub
garde la forme de son image. Les fichiers `exemple_*.png` peuvent être supprimés.

## Réglages

| Section | Clé | Défaut | Rôle |
|---|---|---|---|
| Déclenchement | Mode | OnePlayerPerDay | `RandomDuringRound`, `OnePlayerPerDay` ou `AllPlayersOnLanding` |
| Déclenchement | ChanceBenediction | 0.25 | Probabilité d'une bénédiction au lieu d'une malédiction |
| Déclenchement | IntervalleMin / IntervalleMax | 60 / 180 | Délai entre deux tirages en mode `RandomDuringRound` (s) |
| Effets | Duree | 120 | Durée d'un effet (s), 0 = jusqu'au départ du vaisseau |
| Malediction - X / Benediction - X | Active, Duree | true, -1 | Une section par effet : activation, durée propre (-1 = durée globale) et réglages de l'effet |
| Debug | Active / Touche | true / F8 | Touche de test pour l'hôte |
| Debug | EffetForce | (vide) | Force un effet précis avec la touche de test, par ex. `Ivresse` ou `Paranoia` |

## Effets

| Effet | Type | Ce qu'il fait |
|---|---|---|
| JambesDePlomb | Malédiction | Vitesse −40 % |
| GraviteEcrasante | Malédiction | Sauts deux fois moins hauts |
| Ivresse | Malédiction | Vision du TZP, voix qui ondule pour les autres, déplacements qui dérivent |
| Paranoia | Malédiction | Faux bruits de pas, de monstres et de portes, faux monstres qui foncent sur toi en criant puis disparaissent (visibles par toi seul) |
| MonsterPsychose | Malédiction | Tes coéquipiers ressemblent à des monstres tirés au hasard (vraie voix, noms, scan et objets cachés, réglable) |
| EnduranceInfinie | Bénédiction | Sprint illimité |
| SpamPubs | Malédiction | Des fausses pubs envahissent l'écran avec le jingle de pub du jeu (images du dossier `Pubs`) |
| LampeFrontale | Bénédiction | Faisceau de lampe torche plus puissant fixé à ta tête (puissance, portée, angle réglables) |
