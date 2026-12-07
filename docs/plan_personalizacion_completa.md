# Plan Maestro — Fase 2: Personalización Completa de Menús, Fondos, Carga y Clases (TF2 Studio)

> **Propósito del documento:** Continuación directa de `PLAN_SIGUIENTE_NIVEL.md` (tras completar las Fases 1–21 y `180/180` pruebas). Cubre todas las personalizaciones clave de *Team Fortress 2* fuera del núcleo básico de combate: **fondos del menú principal e inicio**, **video de entrada**, **música del menú**, **pantalla de carga y estadísticas**, **selector de equipo**, **chat**, **menús de Engineer/Spy** y **objetivos de mapa (KOTH / Payload)**.
>
> **Regla base intacta:** Ningún archivo se genera desde cero; toda pantalla o recurso parte de `Templates/DefaultTF2/` (o extracción verificada desde `tf2_misc_dir.vpk`) mediante edición VDF sin pérdidas y empaquetado seguro en `tf/custom/<NombreHUD>/`.

---

## 1. Prioridad Previa: Paquetes NuGet, Extensiones y Capacidades de Plataforma

Antes de implementar cualquiera de las ramas de este plan, se mantiene la política estricta de dependencias cero:

### 1.1 Stack actual (sin paquetes NuGet nuevos requeridos)
| Necesidad técnica | Cómo se resuelve sin NuGet nuevos | Proyecto |
| :--- | :--- | :--- |
| **Importar `.png`, `.jpg`, `.jpeg`, `.bmp` para fondos de menú** | `System.Windows.Media.Imaging.BitmapDecoder` (nativo de WPF `net10.0-windows`) decodifica la imagen a píxeles `BGRA`/`RGBA` y pasa el buffer a `VtfGenerator.CreateVtfFromRgba(...)`. | `TF2Studio.App` → `TF2Studio.HUD` |
| **Generación `.vtf` widescreen y normal (`materials/console/`)** | `VtfGenerator` existente (VTF v7.2, potencia de 2, flags `ClampS | ClampT | NoMip | NoLod`). | `TF2Studio.HUD` |
| **Video de inicio (`media/startupvids.txt`)** | Generación de texto plano en UTF-8 sin BOM (`media/startupvids.txt` vacío para saltar intro o apuntando a `.bik`). | `TF2Studio.HUD` |
| **Música del menú (`gamestartup*.mp3` / `.wav`)** | Copia y validación directa de archivos `.mp3` / `.wav` hacia `sound/ui/gamestartup1.mp3`..`28.mp3` (el motor Source reproduce `.mp3` y `.wav` nativos en música de menú). | `TF2Studio.HUD` |
| **Nuevas pantallas `.res` (Carga, Equipo, Chat, Engineer, Spy, KOTH, Payload)** | `VdfParser` / `VdfSerializer` / `HudScreenParser` / `Tf2LocalizationService` ya existentes. | `TF2Studio.HUD` |

### 1.2 Paquetes opcionales diferidos
* **No instalar ningún paquete NuGet nuevo** en las Ramas 4, 5 y 6.
* Solo si en el futuro se quisiera reproducir vista previa de `.mp3` o `.bik` dentro del propio IDE sin usar el reproductor del sistema, se evaluaría `NAudio` o `MediaElement` nativo de WPF (siendo `MediaElement` ya nativo en WPF sin NuGet).

### 1.3 Reglas obligatorias
1. **MVVM estricto:** Cero lógica de negocio en `*.xaml.cs`.
2. **UTF-8 con BOM (`0xEF 0xBB 0xBF`)** en todo `.xaml` nuevo o editado.
3. **Etapa de desarrollo:** Sin perfiles Release ni instaladores Windows aún; cada rama se valida con `dotnet build`, `dotnet test`, prueba real en `F5` dentro de TF2 y registro en `docs/PROGRESS.md`.

---

## 2. Hoja de Ruta Detallada por Ramas (Ramas 4, 5 y 6)

---

### Rama 4 (`feat/fondos-intro-y-musica`): Fondos de Menú, Video de Inicio y Música (`Proyecto`)

#### 2.1 Experiencia de Usuario (No Técnico)
Dentro de **Proyecto → Configuración de Proyecto...**, se amplía el módulo de extras con opciones claras y en español natural:
* **Fondo del Menú Principal y Pantalla Inicial:**
  * Elegir cualquier imagen `.png` o `.jpg` desde la PC y ver su vista previa inmediata.
  * Un check sencillo: **"Usar mi fondo también en eventos (Navidad / Halloween)"** (para que no lo tapen el árbol de Smissmas o los fondos temporales de temporada).
  * Opción rápida para **Restaurar el puente clásico de TF2**.
* **Video de Inicio (Intro de Valve):**
  * Switch directo: **"Saltar video de inicio al abrir TF2"** (arranca el juego directo sin la cinemática de Valve).
  * Selector opcional por si el usuario tiene un video `.bik` personalizado.
* **Música del Menú Principal:**
  * Selector para elegir una pista `.mp3` o `.wav` propia que suene al abrir TF2, con botón **▶ Escuchar** y botón **Restaurar música original**.

#### 2.2 Especificación Técnica
1. **Modelos (`TF2Studio.Core/Entities/ProjectExtrasConfig.cs`):**
   * Agregar `MenuMediaSettings`:
     * `CustomBackgroundImagePath` (ruta relativa guardada o estado activo), `OverrideSeasonalBackgrounds` (`bool`, default `true` cuando hay fondo custom).
     * `SkipStartupVideo` (`bool`), `CustomStartupVideoPath` (`string?`).
     * `CustomMenuMusicPath` (`string?` hacia `sound/ui/gamestartup1.mp3` o `.wav`).
2. **Servicio de Fondos de Consola (`TF2Studio.HUD/Services/MenuBackgroundService.cs`):**
   * A partir de píxeles RGBA decodificados (redimensionando a `1024×1024` o `2048×1024` según relación de aspecto), generar `.vtf` con `VtfGenerator` y escribir los pares estándar en `materials/console/`:
     * `background01.vtf` + `background01_widescreen.vtf` (fondo de arranque inicial)
     * `background_2fort.vtf` + `background_2fort_widescreen.vtf`
     * `background_upward.vtf` + `background_upward_widescreen.vtf`
     * `background_gravelpit.vtf` + `background_gravelpit_widescreen.vtf`
     * `background_mvm.vtf` + `background_mvm_widescreen.vtf`
     * `background_xmas2011.vtf` + `background_xmas2011_widescreen.vtf`
   * Si `OverrideSeasonalBackgrounds == true`, actualizar de forma segura `resource/ui/mainmenuoverride.res` (`Background` / bloques `if_halloween_*` / `if_christmas`) o `scripts/chapterbackgrounds.txt` usando el parser VDF/texto, y restaurar/limpiar al desactivar.
3. **Video de Inicio y Música (`TF2Studio.HUD/Services/StartupAndMusicService.cs`):**
   * **Video:** escribir `media/startupvids.txt` vacío (o sin entradas `media/valve.bik`) cuando `SkipStartupVideo == true`, o copiando el `.bik` custom a `media/` y referenciándolo en `startupvids.txt`. Al desactivar, eliminar `media/startupvids.txt` del proyecto y de `tf/custom/`.
   * **Música:** validar extensión `.mp3` / `.wav` (y si es `.wav`, validar PCM 16-bit con `Tf2AudioAssetService`), copiar a `sound/ui/gamestartup1.mp3` (o `.wav`) e integrar vista previa en `WaveAudioPreviewService` / `MediaPlayer` de WPF.
4. **UI (`ProjectExtrasWindow.xaml`, `ProjectExtrasViewModel.cs`):**
   * Nueva pestaña **Fondos y Entrada** (con vista previa de la imagen elegida, toggle de eventos, toggle de saltar intro y selector de música) + integración en **Empaquetado (`InstallToCustomAsync` / `ExportHudAsync`)** copiando `media/` además de `materials/console/` y `sound/ui/`.

---

### Rama 5 (`feat/pantallas-carga-equipo-y-chat`): Pantalla de Carga, Selector de Equipo y Chat

#### 2.3 Experiencia de Usuario (No Técnico)
* **3 nuevas pantallas muy visibles en el árbol lateral:**
  1. **Pantalla de carga y estadísticas** (bajo *Menú*): editar la vista que aparece al entrar a un mapa (*"Tu informe de actuación"*, *"Tus mejores momentos"*, nombre del mapa y barra de progreso).
  2. **Selector de equipo** (bajo *Menú*): personalizar la pantalla de elegir **BLU** o **RED** (y botón aleatorio/espectador) al entrar a partida.
  3. **Chat en partida** (bajo *En partida*): mover, redimensionar y cambiar la fuente o el fondo del cuadro de chat cuando hablas con el equipo/servidor.

#### 2.4 Especificación Técnica
1. **Plantillas (`Templates/DefaultTF2/`):**
   * Verificar que `resource/ui/statsummary.res`, `resource/ui/loadingdialog.res`, `resource/ui/loadingdialognobanner.res`, `resource/ui/teammenu.res` y `resource/ui/basechat.res` existan en `Templates/DefaultTF2/` (y si alguno no estuviera entre los 305 archivos iniciales, extraerlo automáticamente desde `tf2_misc_dir.vpk` al crear/abrir o incorporarlo a `Templates/DefaultTF2/`).
2. **Catálogo y Parser (`HudScreenCatalog.cs`, `HudScreenParser.cs`, `HudControlDisplayNames.cs`):**
   * Registrar:
     * `"loading_stats"` → *Pantalla de carga y estadísticas* (`resource/ui/statsummary.res`, categoría *Menú*).
     * `"loading_dialog"` → *Barra de carga* (`resource/ui/loadingdialog.res`, categoría *Menú*).
     * `"team_menu"` → *Selector de equipo* (`resource/ui/teammenu.res`, categoría *Menú*).
     * `"in_game_chat"` → *Chat en partida* (`resource/ui/basechat.res`, categoría *En partida*).
   * Añadir nombres amigables y tokens de vista previa en `Tf2LocalizationService` (`%maplabel%` → `"2FORT"`, `%gametype%` → `"CAPTURA LA BANDERA"`, `%tip%` → `"Consejo de clase..."`, `%chat%` → `"[Equipo] Medic: ¡Listo!"`).

---

### Rama 6 (`feat/menus-clase-y-objetivos`): Menús de Engineer/Spy y Objetivos de Mapa

#### 2.5 Experiencia de Usuario (No Técnico)
* **Menús tácticos por clase (bajo *En partida*):**
  * **Construir (Engineer):** mover y estilizar las 4 tarjetas de Centinela, Dispensador, Entrada y Salida de Teleportador.
  * **Destruir (Engineer):** editar el menú rápido de demolición.
  * **Disfraz (Spy):** editar el menú de selección de disfraz del Spy.
* **Objetivos de mapa (bajo *En partida*):**
  * **Cronómetro KOTH:** mover los relojes BLU/RED de Rey de la Colina (`viaduct`, `harvest`, etc.).
  * **Carreta (Payload):** mover la barra de progreso de la vagoneta (`badwater`, `upward`).

#### 2.6 Especificación Técnica
1. **Catálogo y Parser (`HudScreenCatalog.cs`, `HudScreenParser.cs`):**
   * Verificar/incluir en `Templates/DefaultTF2/`:
     * `resource/ui/build_menu/hudmenuengybuild.res` (y su contenedor `HudMenuEngyBuild` en `scripts/hudlayout.res`)
     * `resource/ui/destroy_menu/hudmenuengydestroy.res` (`HudMenuEngyDestroy` en `scripts/hudlayout.res`)
     * `resource/ui/disguise_menu/hudmenuspydisguise.res` (`HudMenuSpyDisguise` en `scripts/hudlayout.res`)
     * `resource/ui/hudobjectivekothtimepanel.res` (`HudObjectiveKothTimePanel`)
     * `resource/ui/hudescort.res` (`HudEscort` / `ObjectiveStatusEscort`)
   * Reutilizar `SaveMergedHudLayoutBlockAsync` para guardar sus contenedores en `scripts/hudlayout.res` sin pisar `HudWeaponAmmo`, `HudDeathNotice` ni `TF2StudioCrosshair`.

---

## 3. Plan de Pruebas y Cierre por Rama

| Rama | Suite de Pruebas | Verificación obligatoria |
| :--- | :--- | :--- |
| **Rama 4** (`feat/fondos-intro-y-musica`) | `Phase22BackgroundIntroAndMusicTests.cs` | Generación VTF `materials/console/*_widescreen.vtf`, `media/startupvids.txt` reversible, copia de `gamestartup1.*` y copia en `InstallToCustomAsync` + prueba real al abrir TF2 (`F5`). |
| **Rama 5** (`feat/pantallas-carga-equipo-y-chat`) | `Phase23LoadingTeamAndChatTests.cs` | Carga/guardado lossless de `statsummary.res`, `loadingdialog.res`, `teammenu.res`, `basechat.res` y verificación en pantalla de carga, selección de equipo y chat dentro de TF2. |
| **Rama 6** (`feat/menus-clase-y-objetivos`) | `Phase24ClassMenusAndObjectivesTests.cs` | Carga/guardado sincronizado con `scripts/hudlayout.res` de menús Engineer/Spy y paneles KOTH/Payload, más prueba con Engineer/Spy/Payload en partida. |

Al cierre de cada rama:
* `0` advertencias y `0` errores en `dotnet build TF2Studio.slnx --no-restore`.
* `100%` de pruebas pasando en `dotnet test TF2Studio.slnx --no-build`.
* UTF-8 con BOM verificado en todos los `.xaml` y `docs/PROGRESS.md` actualizado.
