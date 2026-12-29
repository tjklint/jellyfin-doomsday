<div align="center">

# DOOMSDAY

**Franchise watch orders for Jellyfin.**<br>
The MCU, Star Wars, Star Trek, Middle-earth, X-Men and more as road maps, with playlists in any order.<br>
Or build your own franchise from your library, down to single episodes.

[![Jellyfin 10.x: 10.10 and 10.11](https://img.shields.io/badge/Jellyfin%2010.x-10.10%20%7C%2010.11-00a4dc?style=for-the-badge&logo=jellyfin&logoColor=white)](#install)
[![Jellyfin 12.x: 12.4 and up](https://img.shields.io/badge/Jellyfin%2012.x-12.4%2B-00a4dc?style=for-the-badge&logo=jellyfin&logoColor=white)](#install)
[![Latest release](https://img.shields.io/github/v/release/tjklint/jellyfin-doomsday?style=for-the-badge&label=Release&color=e23636)](https://github.com/tjklint/jellyfin-doomsday/releases/latest)
[![Total downloads](https://img.shields.io/github/downloads/tjklint/jellyfin-doomsday/total?style=for-the-badge&logo=github&label=Total%20downloads)](https://github.com/tjklint/jellyfin-doomsday/releases)
[![GitHub stars](https://img.shields.io/github/stars/tjklint/jellyfin-doomsday?style=for-the-badge&logo=github&label=Stars&color=f5c518)](https://github.com/tjklint/jellyfin-doomsday/stargazers)

**[🗺️ Browse the watch orders](https://tjklint.com/jellyfin-doomsday/)** · **[Install](#install)** · **[Use](#use)** · **[Add a franchise](CONTRIBUTING.md)**

<img src="docs/media/demo.gif" alt="Scrolling the Doomsday map: hero, countdown, Phase One chapter, posters along the road" width="760">

⭐ **Like it? [Star the repo](https://github.com/tjklint/jellyfin-doomsday) to support me** and help other Jellyfin users find it.

</div>

## What you get

- 🗺️ **Road maps**: 33 franchises, from the MCU to Middle-earth, many added by the community.
- 🧱 **Build your own**: Not just premade franchises. Turn any movies, shows or collections in your library into a franchise with its own road map.
- ✂️ **Split seasons by episode**: Cut a season at any episode, so half a season plays before a crossover and the rest after it, or interleave two shows episode by episode.
- 🧭 **Real watch orders**: Release, story order, and fan favourites like the *Machete order* and *Road to Secret Wars*.
- ✅ **Your progress**: From Jellyfin's watch history, plus titles you saw elsewhere.
- 🦸 **Character debuts**: Who shows up first in every chapter.
- 🎞️ **Playlists and collections**: In route order, with their own covers.
- 📨 **Seerr requests**: Request what you're missing, if your admin connects Seerr.
- ✏️ **Your own order**: Drag, skip and add titles.
- ⏳ **A countdown**: To *Avengers: Secret Wars*.

<details>
<summary><b>All 33 franchises</b></summary>
<br>

Marvel Cinematic Universe · Star Wars · Star Trek · Middle-earth · Harry Potter · James Bond · X-Men · Jurassic Park · Fast & Furious · John Wick · Mission: Impossible · Indiana Jones · Rocky · Transformers · DC Extended Universe · DC Animated Universe · Arrowverse · Doctor Who · The Boys · The Hunger Games · Alien & Predator · The Matrix · Mad Max · The Conjuring Universe · Final Destination · Avatar: The Last Airbender · Breaking Bad · Evil Dead · Unbreakable Trilogy · MonsterVerse · Blade Runner · Battlestar Galactica · Stargate · Dragon Ball

</details>

<p align="center">
  <img src="docs/media/picker.jpg" alt="The franchise picker: franchises on shelves, each with its emblem and how much of it is in the library" width="600">
</p>

<table>
  <tr>
    <td width="66%"><img src="docs/media/chapter.jpg" alt="Phase One chapter with character debuts and the road of posters"></td>
    <td rowspan="2"><img src="docs/media/mobile.jpg" alt="The map on a phone"></td>
  </tr>
  <tr>
    <td><img src="docs/media/finale.jpg" alt="The Avengers: Secret Wars finale, with God Emperor Doom on his throne"></td>
  </tr>
</table>

> [!NOTE]
> No studio artwork ships with the plugin: posters come from your library or your server's TMDB provider. Emblems are from [game-icons.net](https://game-icons.net) ([credits](web/public/emblems/CREDITS.md)).

## Install

Works on **Jellyfin 10.x** (10.10 and 10.11) and **Jellyfin 12.x** (12.4 and up); Jellyfin picks the right build for your server. In *Dashboard → Plugins → Repositories*, add:

```
https://raw.githubusercontent.com/tjklint/jellyfin-doomsday/gh-pages/manifest.json
```

Install **Doomsday** from the catalog and restart.

## Use

Open `https://<your-jellyfin>/Doomsday/`.

> [!TIP]
> Install [File Transformation](https://github.com/IAmParadox27/jellyfin-plugin-file-transformation) for a header button, and [Plugin Pages](https://github.com/IAmParadox27/jellyfin-plugin-pages) to open the map inside Jellyfin.

<img src="docs/media/inapp.jpg" alt="The map open inside Jellyfin, with the Doomsday button in the header" width="100%">

Admins can hide franchises or give one its own header button.

<img src="docs/media/franchise-buttons.jpg" alt="Doomsday, Star Trek and Star Wars buttons in Jellyfin's header" width="480">

<img src="docs/media/starwars.jpg" alt="Star Wars open inside Jellyfin from its header button, with the release, chronological and Machete order routes" width="100%">

Save any route as a playlist (plays in order in every app) or a collection (some apps re-sort these).

<table>
  <tr>
    <td width="50%"><img src="docs/media/covers.jpg" alt="Doomsday's route covers on Jellyfin's Collections and Playlists pages"></td>
    <td width="50%"><img src="docs/media/franchise-covers.jpg" alt="Collection covers for Star Wars, Middle-earth, Star Trek and X-Men routes"></td>
  </tr>
</table>

### Build your own franchise

Admins can build a franchise from anything in the library: open *Edit* next to the franchises and choose **Build your own**. Add movies, shows or a whole collection, put them in order, split them into chapters, and give it a name, colour and icon. Search also finds titles you don't have yet: they sit on the road as missing, ready to request through Seerr. It gets the same road map, progress and playlists as the premade ones.

A show can cover chosen seasons, and **Split after** cuts a season at any episode. Each part is its own stop you can move anywhere, so you can watch half of *Arrow* season 3, then *The Flash* up to the crossover, then the rest of *Arrow*. **Join** puts the parts back together. Premade packs use the same splits: the Arrowverse pack splits every season at its crossovers.

<img src="docs/media/split-season.jpg" alt="Building an Arrowverse franchise: Arrow season 3 and The Flash season 1 each split at episode 8 and interleaved" width="100%">

## Develop

Node 22+, Docker, and the .NET 10 SDK (or Docker).

```bash
cd web && npm ci && npm run build && cd ..   # builds the map into the plugin
dotnet build -c Release && dotnet test -c Release
dev/up.sh                                    # Jellyfin 12.4 on :8097 with placeholder media, login dev/dev
```

`cd web && npm run dev` reloads the UI live. Franchises live in [`packs/`](packs/).

## Contributing

New franchises are one JSON file; see [CONTRIBUTING.md](CONTRIBUTING.md).

## Support

<div align="center">

If Doomsday made your rewatch better, **[give it a ⭐ on GitHub](https://github.com/tjklint/jellyfin-doomsday)**.<br>
Stars help other Jellyfin users find it, and they're the best way to support me.

<a href="https://star-history.com/#tjklint/jellyfin-doomsday&Date">
  <img src="https://api.star-history.com/svg?repos=tjklint/jellyfin-doomsday&type=Date" alt="Star history for jellyfin-doomsday" width="600">
</a>

</div>

## License

[GPL-3.0](LICENSE)
