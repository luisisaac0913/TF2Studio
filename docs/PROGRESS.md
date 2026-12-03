# Progreso de Implementación — TF2 Studio (v2.0)

Registro limpio de avance desde la especificación v2.0 ([docs/tf2studio (1).md](tf2studio%20(1).md)).

---

## Paso 1 — Reinicio y limpieza segura (Completado)

- [x] Conservación intacta de `TF2Studio.slnx`, los 6 archivos `.csproj`, sus referencias entre proyectos y paquetes NuGet ya instalados.
- [x] Conservación del documento maestro v2.0 ([docs/tf2studio (1).md](tf2studio%20(1).md)).
- [x] Limpieza de código C#, XAML, diccionarios de estilos y pruebas previas, manteniendo `App.xaml`/`App.xaml.cs` (`: System.Windows.Application`) y `MainWindow.xaml`/`MainWindow.xaml.cs`.

---

## Fase 1 (v2.0) — Base + Inicio + Nuevo Proyecto + Plantilla Base Real (Completada)

- [x] **Infraestructura base:** DI con `Microsoft.Extensions.DependencyInjection`, logging diario con `Serilog` en `%LocalAppData%\TF2Studio\Logs\tf2studio-.log`, `WPF-UI` con Tema Oscuro/Claro en tiempo real y alto contraste en botones primarios (`TextOnAccentBrush`, `AccentButtonForeground*`, `TextOnAccentFillColor*`), y patrón MVVM limpio sin lógica de negocio en code-behind.
- [x] **Pantalla 1 — Inicio (fiel al boceto):** lista filtrable de proyectos recientes con menú `...` (**Abrir**, **Cambiar nombre**, **Borrar**), botones **Nuevo proyecto** / **Cargar proyecto**, **Buscar actualizaciones** y `Version 1.0.0`.
- [x] **Modal Nuevo Proyecto (fiel al boceto):** **Nombre del proyecto**, **Ubicación del proyecto** con `OpenFolderDialog`, botón **Crear**, y tarjetas visuales **HUD** (azul) vs **Modelo** (rojo).
- [x] **Plantilla base real (`Templates/DefaultTF2/`):** poblada con **305 archivos** oficiales de TF2 extraídos de `tf2_misc_dir.vpk` tomando como referencia estructural las rutas de ToonHUD, copiada al directorio de salida desde `TF2Studio.App.csproj` y resuelta por `DefaultHudTemplateProvider`.
- [x] **Enlace de Modelo:** pantalla selector **Arma / Personaje** (`ModelSelectorView`).

---

## Fase 2 (v2.0) — Motor VDF (`.res`) + Editor Visual de HUD (Completada)

- [x] **Motor KeyValues (VDF) sin pérdida (`TF2Studio.HUD/Vdf/`):** `VdfNode`, `VdfParser`, `VdfSerializer` con preservación exacta de comentarios `//`, directivas `#base`, condicionales `[$WIN32]`/`[$X360]`, bloques `if_mvm` y propiedades no tocadas por el editor.
- [x] **Coordenadas VGUI (`VguiLayoutResolver`):** traducción de coordenadas reales de TF2 (`120`, `c-100`, `cs-0.5`, `r50`, `f0`, `f-3`, `pin_to_sibling`) hacia lienzo lógico `854x480` y conversión inversa.
- [x] **Esquema y catálogo (`ClientSchemeService`, `HudScreenCatalog`, `HudScreenParser`):** mapeo amigable en español (`Menú`: *Inventario*, *Tienda*, *Selector de modo*, *Clase*, *Equipamiento*, *Menú principal*; `En partida`: *Salud*, *Munición*, *Marcador*, *Tiempo de partida*, *Carga Medic*), resolución de `#base` en lectura y edición global de `ClientScheme.res`.
- [x] **Deshacer / Rehacer y exportación (`UndoRedoService`, `HudScreenService`):** pila reversible (`Ctrl+Z` / `Ctrl+Y`), guardado atómico de `.res` y `ClientScheme.res` con `.bak`, importación de `PNG` y `GIF` a `materials/vgui/custom/`, y exportación a carpeta destino con advertencia informativa honesta cuando hay archivos `.gif`.
- [x] **Pantalla 2 — Editor Visual de HUD (`HudWorkspaceView.xaml` + `ElementDetailWindow.xaml`):**
  - Menú superior (`Archivo`, `Ver -> Elementos ocultos`, `Herramientas -> Chat IA`).
  - Panel izquierdo con árbol `Elementos` y paleta `Agregar elementos` (`Texto`, `Cuadrado`, `Círculo`, `PNG`, `GIF`).
  - Lienzo central interactivo con hitboxes movibles y redimensionables mediante `HitboxInteractionBehavior`, vista previa animada de GIF (`AnimatedGifImage`), menú contextual de clic derecho hacia `ElementDetailWindow`, y barra inferior `Ajustes globales` (`Color de fuente`, `Tipo de fuente`).
  - Panel derecho `Elemento seleccionado` (`Color de fondo`, `Color de fuente`, `Tipo de fuente`, `Tamaño`, `Opacidad`, posición `X`/`Y`, `Texto`, `Visible`).
  - Code-behind (`HudWorkspaceView.xaml.cs` y `ElementDetailWindow.xaml.cs`) libres de lógica de negocio.

### Archivos agregados/actualizados en Fase 2

- **HUD:** `TF2Studio.HUD/Vdf/VdfNode.cs`, `VdfParser.cs`, `VdfSerializer.cs`; `TF2Studio.HUD/Layout/VguiLayoutResolver.cs`; `TF2Studio.HUD/Models/HudVisualElement.cs`, `HudScreenDocument.cs`; `TF2Studio.HUD/Scheme/ClientSchemeService.cs`; `TF2Studio.HUD/Screens/HudScreenCatalog.cs`, `HudScreenParser.cs`; `TF2Studio.HUD/Services/HudScreenService.cs`
- **Application:** `TF2Studio.Application/Interfaces/IUndoRedoService.cs`, `IFilePickerService.cs`, `IDialogService.cs`; `TF2Studio.Application/Services/UndoRedoService.cs`
- **App:** `TF2Studio.App/Behaviors/TreeViewSelectionBehavior.cs`, `HitboxInteractionBehavior.cs`; `TF2Studio.App/Controls/AnimatedGifImage.cs`; `TF2Studio.App/Services/WpfFilePickerService.cs`, `WpfDialogService.cs`; `TF2Studio.App/ViewModels/HudTreeNodeViewModel.cs`, `HudCanvasItemViewModel.cs`, `HudUndoActions.cs`, `ElementDetailViewModel.cs`, `HudWorkspaceViewModel.cs`, `MainViewModel.cs`; `TF2Studio.App/Views/HudWorkspaceView.xaml(.cs)`, `ElementDetailWindow.xaml(.cs)`; `TF2Studio.App/App.xaml.cs`
- **Tests:** `TF2Studio.Tests/VdfParserTests.cs`, `VguiLayoutResolverTests.cs`, `HudEditorServicesTests.cs`

### Verificación

- `dotnet build TF2Studio.slnx --no-restore --disable-build-servers -m:1`: **Correcta** — **0 advertencias, 0 errores**.
- `dotnet test TF2Studio.slnx --no-build --disable-build-servers -m:1`: **36/36 pruebas superadas**.

---

## Fase 6 (v2.0) — Exportación, Instalación segura en `tf/custom/` y Selector visual de color (Completada)

- [x] **Selector visual de color (`ColorPickerWindow` + `ColorPickerViewModel`):**
  - Paleta rápida TF2 + deslizadores R, G, B y Alfa + Hex sincronizado con conversión automática al formato `"R G B A"`.
  - Botón swatch clickeable junto a **Color de fondo** y **Color de fuente** en el panel derecho (`Elemento seleccionado`), en `ElementDetailWindow` y en **Ajustes globales**, conservando el campo de texto para nombres de `ClientScheme` (`TanLight`, `HudWhite`, `Blank`, etc.).
- [x] **Detección y selección directa de TF2 (`ITf2InstallationService` / `Tf2InstallationService`):**
  - Detección automática en rutas estándar de Steam y `libraryfolders.vdf`, más selección manual directa de carpeta `tf` o `tf/custom` guardada en `preferences.json` (`UserPreferences.Tf2Directory`).
- [x] **Exportación e Instalación segura en `tf/custom/` (`ExportHudWindow` + `HudScreenService`):**
  - Validación previa de `info.vdf` (`ui_version "3"`) y recursos HUD (`resource/`, `scripts/`, `materials/`), con advertencia informativa no bloqueante para archivos `.gif`.
  - Diálogo `Archivo → Exportar` con **Exportar a carpeta**, **Instalar en TF2 (`tf/custom/<NombreHUD>/`)** y **Desinstalar de `tf/custom/`**.
  - Aviso explícito si se detecta **otro HUD instalado en `tf/custom/`** (carpetas con `info.vdf` o `resource/ui/`) para evitar conflictos en el juego.
  - Confirmación explícita y copia de seguridad automática en `Backups/` antes de sobrescribir un HUD existente con el mismo nombre.

- [x] **Conversión automática `PNG` → `.vtf` + `.vmt` (`PngDecoder`, `VtfGenerator`, `HudScreenService`):**
  - Generador en C# puro de texturas **VTF v7.2 RGBA8888** sin compresión (redimensionando a potencia de 2 válida para Source Engine) y material **`.vmt` `UnlitGeneric`** (`$basetexture`, `$translucent 1`, `$vertexalpha 1`, `$vertexcolor 1`, `$ignorez 1`) en `materials/vgui/tf2studio/<nombre>.vtf` y `.vmt`, referenciado en `.res` con `"image" "tf2studio/<nombre>"` y `"scaleImage" "1"`.
- [x] **Opacidad sólida al 100% en `Cuadrado` / `Círculo`:** `Cuadrado` usa `ControlName "Panel"` con `bgcolor_override` (`R G B 255`), `PaintBackgroundType "0"`, `paintbackground "1"`, `alpha "255"` y `zpos "20"`, y `Círculo` usa alfa `255` por defecto.
- [x] **Ajuste visual en `HudWorkspaceView.xaml`:** separación por columnas con `TextTrimming="CharacterEllipsis"` en la cabecera del lienzo entre la ruta `.res` y el aviso de clic derecho.

### Archivos agregados/actualizados en Fase 6

- **Core:** `TF2Studio.Core/Entities/UserPreferences.cs`, `TF2Studio.Core/DTOs/ProjectDtos.cs`
- **Application:** `TF2Studio.Application/Interfaces/ITf2InstallationService.cs`, `IDialogService.cs`
- **HUD:** `TF2Studio.HUD/Materials/PngDecoder.cs`, `VtfGenerator.cs`; `TF2Studio.HUD/Models/HudVisualElement.cs`; `TF2Studio.HUD/Screens/HudScreenParser.cs`; `TF2Studio.HUD/Services/HudScreenService.cs`; `TF2Studio.HUD/Vdf/VdfNode.cs`
- **Infrastructure:** `TF2Studio.Infrastructure/Services/Tf2InstallationService.cs`, `TF2Studio.Infrastructure/DependencyInjection/InfrastructureServiceCollectionExtensions.cs`
- **App:** `TF2Studio.App/ViewModels/ColorPickerViewModel.cs`, `ExportHudViewModel.cs`, `ElementDetailViewModel.cs`, `HudCanvasItemViewModel.cs`, `HudWorkspaceViewModel.cs`, `MainViewModel.cs`; `TF2Studio.App/Views/ColorPickerWindow.xaml(.cs)`, `ExportHudWindow.xaml(.cs)`, `ElementDetailWindow.xaml`, `HudWorkspaceView.xaml`; `TF2Studio.App/Themes/Controls.xaml`; `TF2Studio.App/Services/WpfDialogService.cs`
- **Tests:** `TF2Studio.Tests/Phase6ExportAndColorTests.cs`, `HudEditorServicesTests.cs`, `VtfMaterialTests.cs`

### Verificación

- `dotnet build TF2Studio.slnx --no-restore --disable-build-servers -m:1`: **Correcta** — **0 advertencias, 0 errores**.
- `dotnet test TF2Studio.slnx --no-build --disable-build-servers -m:1`: **43/43 pruebas superadas** (`0` fallidas, `0` omitidas).

---

## Fase 6.5 (v2.1) — Pulido del Editor y "Editar en detalle" v2 (Completada)

- [x] **Preservación de botones y controles nativos TF2 (`HudScreenParser`, `HudCanvasItemViewModel`, `HudWorkspaceViewModel`):**
  - Los controles nativos (`CExImageButton`, `CExButton`, `CTFImagePanel`) sin `bgcolor_override` ya no reciben `bgcolor_override`, `fillcolor`, `paintbackground "1"` ni `ControlName "Panel"` al seleccionarse o moverse; esas propiedades solo se escriben si el usuario modifica explícitamente el color de fondo (`BgColorModifiedByUser`).
  - Mejora de `ResolveElementsRootBlock` para no descender por error dentro de un único botón con `SubImage`.
- [x] **Eliminar / ocultar elementos con deshacer (`DeleteKeyCommandBehavior`, `RemoveHudElementAction`, `HudWorkspaceView.xaml`):**
  - Botón **Eliminar elemento** en el panel derecho (`Elemento seleccionado`), opción en el menú contextual del lienzo y soporte para la tecla `Supr`/`Delete` (sin interferir al escribir en `TextBox` o `ComboBox` editables).
  - Los elementos añadidos por el editor (`TF2Studio_*`) se eliminan del `.res` y los controles nativos de TF2 se ocultan mediante `"visible" "0"`, todo reversible con `Ctrl+Z` / `Ctrl+Y`.
- [x] **Cadenas `pin_to_sibling`, expresiones VGUI y nombres amigables (`VguiLayoutResolver`, `HudScreenParser`, `HudControlDisplayNames`):**
  - Evaluación de expresiones simples `+/-` (como `"c-208+273"` en `mainmenuoverride.res`) y resolución iterativa de cadenas `pin_to_sibling` (`C -> B -> A`) para evitar botones apilados.
  - Visualización de nombres amigables en español (`FriendlyName`) manteniendo el identificador técnico (`TechnicalId`) y `ControlName` como referencia secundaria.
- [x] **Modal "Editar en detalle" v2 (`ElementDetailViewModel`, `ElementDetailWindow.xaml`, `ClientSchemeService`):**
  - Vista previa aislada fiel con sub-elementos (`SubImage`, iconos y etiquetas), fondo, fuente, imagen `.png`/`.gif` y bordes resueltos o personalizados.
  - **Control de capas (`zpos`):** lista ordenada de capas de la pantalla actual con botones **Subir capa** / **Bajar capa**.
  - **Bordes:** botón **Quitar borde original** (`NoBorder` + `"paintborder" "0"`) y creador de borde personalizado (color RGBA/selector visual, grosor 1–8 px, esquinas redondeadas o imagen PNG convertida automáticamente a `.vtf` + `.vmt` mediante `ImportMediaAssetAsync` y registrada como `scalable_image` en `resource/clientscheme.res → Borders`).

### Archivos agregados/actualizados en Fase 6.5

- **HUD:** `TF2Studio.HUD/Screens/HudControlDisplayNames.cs`, `HudScreenParser.cs`; `TF2Studio.HUD/Models/HudVisualElement.cs`; `TF2Studio.HUD/Layout/VguiLayoutResolver.cs`; `TF2Studio.HUD/Scheme/ClientSchemeService.cs`
- **App:** `TF2Studio.App/Behaviors/DeleteKeyCommandBehavior.cs`; `TF2Studio.App/ViewModels/HudCanvasItemViewModel.cs`, `HudUndoActions.cs`, `ElementDetailViewModel.cs`, `HudWorkspaceViewModel.cs`; `TF2Studio.App/Views/HudWorkspaceView.xaml`, `ElementDetailWindow.xaml`
- **Tests:** `TF2Studio.Tests/Phase65EditorPolishTests.cs`

### Verificación

- `dotnet build TF2Studio.slnx --no-restore --disable-build-servers -m:1`: **Correcta** — **0 advertencias, 0 errores**.
- `dotnet test TF2Studio.slnx --no-build --disable-build-servers -m:1`: **47/47 pruebas superadas** (`0` fallidas, `0` omitidas).

---

## Fase 7 (v2.1) — Módulo de Modelos 3D (`Arma` / `Personaje`) (Completada)

- [x] **Nuevo proyecto `TF2Studio.Models/` y visor 3D (`HelixToolkit.Wpf.SharpDX` + `Assimp`):**
  - Biblioteca `TF2Studio.Models` en `.NET 10`, agregada a `TF2Studio.slnx` bajo `/src/`, conectada con `TF2Studio.Core`, `TF2Studio.Application`, `TF2Studio.App` y `TF2Studio.Tests`.
  - Visor interactivo `Viewport3DX` con rotación, zoom, cámara centrable, grilla de referencia, iluminación y liberación explícita de `DefaultEffectsManager` y `SceneNode` mediante `IDisposable` en `ModelWorkspaceViewModel`, `MainViewModel` y `App.xaml.cs`.
- [x] **Catálogo TF2, lectura `.mdl` / `.obj` y respaldo limpio (`Tf2ModelCatalog`, `MdlHeaderReader`, `ObjMeshLoader`, `ModelPreviewMeshFactory`):**
  - Catálogo base real de **Personajes** (las 9 clases de TF2 en `models/player/*.mdl`) y **Armas** principales en `models/weapons/...`, además de detección de archivos locales del proyecto o carpeta `tf/`.
  - Lectura segura de cabeceras binarias Source `.mdl` (`IDST`, versión, nombre interno, límites `hull`, conteo de bodyparts/texturas), carga directa de `.obj`/`.fbx`/`.glb` con `HelixToolkit.SharpDX.Assimp` + `ObjMeshLoader`, y siluetas/límites proporcionales de respaldo para `.mdl`.
- [x] **Pantalla 3 (`ModelSelectorView`) → Pantalla 4 (`ModelWorkspaceView`):**
  - Navegación directa desde `Arma` / `Personaje` hacia `ModelWorkspaceView` con la distribución de 3 columnas fiel al boceto y code-behind libre de lógica de negocio (`ModelWorkspaceView.xaml` en UTF-8 con BOM).
  - Panel derecho `Importar modelo`: **`IMPORTAR`** (archivo `.mdl`, `.obj`, `.fbx`, `.glb`, `.zip` o carpeta de mod), validación automática de requisitos para TF2 (`.mdl` `IDST` + `.dx90.vtx` + `.vvd` + `models/` + `materials/*.vmt/.vtf`), botón **`Descargar`** (`.zip` con estructura correcta) y botón **`Incrustar en TF2`** (usando `ITf2InstallationService` en `tf/custom/<NombreProyecto>/` con respaldo en `Backups/` si ya existe).

### Archivos agregados/actualizados en Fase 7

- **Models:** `TF2Studio.Models/TF2Studio.Models.csproj`, `Entities/Tf2ModelEntities.cs`, `Catalog/Tf2ModelCatalog.cs`, `Parsing/MdlHeaderReader.cs`, `Parsing/ObjMeshLoader.cs`, `Services/Tf2ModelValidator.cs`, `IModelWorkspaceService.cs`, `ModelWorkspaceService.cs`
- **Core / Application:** `TF2Studio.Core/Enums/AppScreen.cs`; `TF2Studio.Application/Interfaces/INavigationService.cs`, `IFilePickerService.cs`
- **App:** `TF2Studio.App/TF2Studio.App.csproj`, `App.xaml(.cs)`, `Behaviors/SceneNodeGroupBehavior.cs`, `Services/NavigationService.cs`, `WpfFilePickerService.cs`, `ModelPreviewMeshFactory.cs`, `ViewModels/MainViewModel.cs`, `ModelSelectorViewModel.cs`, `ModelWorkspaceViewModel.cs`, `Views/ModelWorkspaceView.xaml(.cs)`
- **Solution & Tests:** `TF2Studio.slnx`; `TF2Studio.Tests/TF2Studio.Tests.csproj`, `Phase7ModelModuleTests.cs`

### Verificación

- `dotnet build TF2Studio.slnx --no-restore --disable-build-servers -m:1`: **Correcta** — **0 advertencias, 0 errores**.
- `dotnet test TF2Studio.slnx --no-build --disable-build-servers -m:1`: **51/51 pruebas superadas** (`0` fallidas, `0` omitidas).

---

## Fase 8 (v2.1) — Pulido final, lector VPK y documentación (Versión en pruebas)

- [x] **Corrección del Tema Claro (`LightTheme.xaml`, `DarkTheme.xaml`, `ThemeService.cs`, `MainWindow.xaml`, `HomeView.xaml`, `ModelSelectorView.xaml`):**
  - Definidos `ApplicationBackgroundBrush` y `SurfaceSecondaryBrush` en ambos diccionarios, reasignación de `ApplicationBackgroundBrush` y del fondo de `MainWindow` después de `ApplicationThemeManager.Apply(...)`, y `Background="{DynamicResource BackgroundBrush}"` en el raíz de las vistas principales para evitar fondos negros tras usar el visor 3D.
- [x] **Pulido de `ModelWorkspaceView` y escaneo real de `tf2_misc_dir.vpk` (`VpkDirectoryReader`, `Tf2ModelCatalog`):**
  - Eliminados botones redundantes de cambio de categoría en la barra superior de `ModelWorkspaceView.xaml` (muestra únicamente `Lista de armas` o `Lista de personajes` según el proyecto y un botón discreto **Volver a Inicio**).
  - Lector en C# puro de directorios Source VPK v1/v2 (`VpkDirectoryReader`) para listar automáticamente los `.mdl` reales bajo `models/weapons/c_models/` y `models/player/` desde `tf2_misc_dir.vpk`, manteniendo el catálogo base como respaldo.
  - Aclaración bajo **`IMPORTAR`** para probar/reemplazar modelos propios (`.obj`, `.fbx`, `.glb`, `.mdl` o `.zip`).
- [x] **Pulido de "Editar en detalle" (`ElementDetailWindow.xaml`, `ElementDetailViewModel.cs`):**
  - Renombrada la opción a **"Imagen de fondo / marco (PNG)"** con botón **`Quitar`** (`ClearBorderImageCommand`) junto a `Elegir PNG...`.
  - Agregado contenido simulado ligero en la vista aislada para contenedores conocidos (`FriendsContainer`, `backpack_panel`, `store_panel`).
- [x] **Documentación pública de estado en desarrollo (`README.md` + `docs/screenshots/`):**
  - Creado [README.md](../README.md) en la raíz describiendo la visión de TF2 Studio, funcionalidades actuales, trabajo pendiente (render `.vtf` nativo en *Editar en detalle* y mallas `.mdl` directas) y enlaces listos a `docs/screenshots/`.
  - *Nota:* Empaquetado/instalador Release diferido intencionalmente mientras continúa la etapa de pruebas.

### Archivos agregados/actualizados en Fase 8

- **Models:** `TF2Studio.Models/Parsing/VpkDirectoryReader.cs`, `Catalog/Tf2ModelCatalog.cs`
- **App:** `TF2Studio.App/Themes/LightTheme.xaml`, `DarkTheme.xaml`; `TF2Studio.App/Services/ThemeService.cs`; `TF2Studio.App/MainWindow.xaml`; `TF2Studio.App/Views/HomeView.xaml`, `ModelSelectorView.xaml`, `ModelWorkspaceView.xaml`, `ElementDetailWindow.xaml`; `TF2Studio.App/ViewModels/MainViewModel.cs`, `ModelWorkspaceViewModel.cs`, `ElementDetailViewModel.cs`
- **Docs & Tests:** `README.md`, `docs/screenshots/.gitkeep`, `docs/PROGRESS.md`, `TF2Studio.Tests/Phase8PolishAndVpkTests.cs`

### Verificación (Versión en pruebas — Fases 1 a 8)

- `dotnet build TF2Studio.slnx --no-restore --disable-build-servers -m:1`: **Correcta** — **0 advertencias, 0 errores**.
- `dotnet test TF2Studio.slnx --no-build --disable-build-servers -m:1`: **53/53 pruebas superadas** (`0` fallidas, `0` omitidas).

---

## Rama Módulo de Modelos 3D — Persistencia de categoría y mallas reales VPK (Completada)

- [x] **Persistencia y apertura directa de categoría (`NavigationService`, `ModelSelectorViewModel`):**
  - `SelectedModelCategory` (`Weapon` / `Character`) se guarda en `.tf2studio.json` y, al reabrir un proyecto `Model` con categoría definida desde Inicio o Cargar proyecto, navega directamente a `ModelWorkspaceView` sin volver a mostrar el selector.
- [x] **Extracción VPK y decodificador de mallas Source Engine en C# puro (`VpkDirectoryReader`, `SourceMdlMeshLoader`, `ModelWorkspaceViewModel`):**
  - Ampliado `VpkDirectoryReader.ReadEntryBytes` para extraer `.mdl`, `.vvd` y `.dx90.vtx` desde `tf2_misc_dir.vpk` y sus bloques `tf2_misc_XXX.vpk` (soporte `PreloadBytes` e índice inline `0x7FFF`).
  - Implementado `SourceMdlMeshLoader` en C# puro leyendo vértices/normales de `.vvd` (`IDSV`, tabla fixup LOD 0), jerarquía `bodyparts`/`models`/`meshes` de `.mdl` (`IDST`) y triángulos (`trilist`/`tristrip`) de `.dx90.vtx`, mostrándose en `Viewport3DX` con normalización de escala y `CullMode="None"`.
  - Corregida ambigüedad de constructores DI en `Tf2InstallationService` para garantizar la detección automática real de Steam/TF2 (308 armas del VPK detectadas).
- [x] **Documentación y capturas reales (`README.md` + `docs/screenshots/`):**
  - Capturadas las 6 pantallas reales de la aplicación en pruebas (`01-inicio.png`, `02-nuevo-proyecto.png`, `03-editor-hud.png`, `04-editar-en-detalle.png`, `05-selector-modelo.png`, `05-visor-modelos-3d.png`) y actualizado `README.md` con propósito, flujo de uso y estado actual.
- [x] **Pruebas unitarias (`Phase9SourceModelTests.cs`):**
  - Verificación de persistencia de `SelectedModelCategory`, extracción VPK con `PreloadBytes` + chunk, carga de mallas `.mdl`/`.vvd`/`.dx90.vtx` y prueba contra `tf2_misc_dir.vpk` real.

### Verificación

- `dotnet build TF2Studio.slnx --no-restore --disable-build-servers -m:1`: **Correcta** — **0 advertencias, 0 errores**.
- `dotnet test TF2Studio.slnx --no-build --disable-build-servers -m:1`: **57/57 pruebas superadas** (`0` fallidas, `0` omitidas).

---

## Rama `feat/editar-en-detalle` — Fuentes reales `.ttf` de TF2 y vistas simuladas interactivas (Completada)

- [x] **Contraste fijo en visor oscuro de `ElementDetailWindow.xaml`:**
  - Título superior (`#F3F4F6`), identificador técnico/control y nota inferior (`#A5ADBA`) en colores claros fijos sobre el fondo `#181B22` para legibilidad total en Tema Claro y Oscuro.
- [x] **Carga de fuentes `.ttf`/`.otf` reales de TF2 (`ClientSchemeService`, `Tf2FontRegistryService`):**
  - Lectura de `CustomFontFiles` y `Fonts` desde `resource/clientscheme.res` (`HudFontBiggerBold`, `HudFontMediumBold`, `HudFontSmallBold`, `TF2Icons`, `TF2 Build`, `TF2 Secondary`, etc.).
  - Registro dinámico de archivos `.ttf`/`.otf` del proyecto, `tf/resource/` o extraídos de `tf2_misc_dir.vpk` en caché local (`%LocalAppData%\TF2Studio\FontCache\`), aplicando las `FontFamily` reales tanto en el lienzo principal como en `ElementDetailWindow`.
- [x] **Vistas simuladas interactivas en tiempo real (`ElementMockPreviewResolver`, `ElementDetailViewModel`, `ElementDetailWindow.xaml`):**
  - Añadido contenido simulado en vivo para **Salud** (`HudPlayerHealth`, `PlayerStatusHealthValue`), **Munición** (`HudAmmoWeapons`, `AmmoInClip`, `AmmoInReserve`), **Marcador** (`scores`, `BluePlayerList`, `RedPlayerList`), **Tarjetas del menú** (`EventPromo`, `RankBorder`, `TooltipPanel`, `MOTD_ShowButtonPanel`, `QuestLogButton`), además de `FriendsContainer`, `backpack_panel` y `store_panel`, reaccionando en tiempo real a color, fuente, texto, borde y capa `zpos`.

### Archivos agregados/actualizados en `feat/editar-en-detalle`

- **HUD:** `TF2Studio.HUD/Models/ElementMockPreviewResolver.cs`; `TF2Studio.HUD/Scheme/ClientSchemeService.cs`
- **App:** `TF2Studio.App/Services/Tf2FontRegistryService.cs`; `TF2Studio.App/App.xaml.cs`; `TF2Studio.App/ViewModels/MainViewModel.cs`, `HudCanvasItemViewModel.cs`, `HudWorkspaceViewModel.cs`, `ElementDetailViewModel.cs`; `TF2Studio.App/Views/ElementDetailWindow.xaml`
- **Tests & Docs:** `TF2Studio.Tests/Phase10DetailAndFontsTests.cs`; `docs/PROGRESS.md`

### Verificación

- `dotnet build TF2Studio.slnx --no-restore --disable-build-servers -m:1`: **Correcta** — **0 advertencias, 0 errores**.
- `dotnet test TF2Studio.slnx --no-build --disable-build-servers -m:1`: **75/75 pruebas superadas** (`0` fallidas, `0` omitidas).

---

## Rama `feat/editar-en-detalle` (Parte 2) — Lector real `.vmt`/`.vtf` y renderizado automático de gráficos TF2 (Completada)

- [x] **Decodificador binario `.vtf` y lector `.vmt` en C# puro (`TF2Studio.HUD/Materials/`):**
  - Implementado `VtfDecoder` soportando `BGRA8888`, `RGBA8888`, `DXT1`, `DXT5` (y variantes comunes de 8/24/32 bits y DXT3), saltando el thumbnail `lowRes` y los mipmaps menores (`Math.Max(1, (w + 3) / 4) * Math.Max(1, (h + 3) / 4) * blockSize`) hasta el mipmap principal.
  - Implementado `VmtMaterialResolver` sobre `VdfParser` (corrigiendo preservación de `\` como separador de rutas en Source VDF/VMT) para extraer `"$basetexture"`, `"$color"`/`"$color2"` y normalizar rutas `../hud/...` respecto a `materials/vgui/`.
- [x] **Indexación rápida VPK y caché de texturas (`VpkDirectoryReader`, `Tf2TextureCacheService`):**
  - Agregado `VpkDirectoryReader.BuildIndex` y `ReadIndexedEntryBytes` para buscar materiales y texturas en proyecto → `tf/materials/` → `tf2_misc_dir.vpk` → `tf2_textures_dir.vpk` con caché en memoria + `%LocalAppData%\TF2Studio\TextureCache\`.
  - Generación de `BitmapSource` congelado para WPF con tinte multiplicativo desde `drawColor` / `image_drawcolor` y soporte en `AnimatedGifImage`.
- [x] **Renderizado automático de controles, bordes `scalable_image` y subelementos (`HudWorkspaceView`, `ElementDetailWindow`):**
  - `HudScreenParser`, `ClientSchemeService`, `HudCanvasItemViewModel` y `ElementDetailViewModel` resuelven automáticamente texturas, tintes y subcontroles hijos reales del `.res` (dejando las vistas simuladas de `ElementDetailWindow` únicamente como respaldo cuando el control de C++ no tiene textura ni subcontroles visibles).

### Archivos agregados/actualizados

- **HUD & Models:** `TF2Studio.HUD/Materials/VtfDecoder.cs`, `VmtMaterialResolver.cs`; `TF2Studio.HUD/Vdf/VdfParser.cs`; `TF2Studio.HUD/Models/HudVisualElement.cs`; `TF2Studio.HUD/Screens/HudScreenParser.cs`; `TF2Studio.HUD/Scheme/ClientSchemeService.cs`; `TF2Studio.Models/Parsing/VpkDirectoryReader.cs`
- **App:** `TF2Studio.App/Services/Tf2TextureCacheService.cs`; `TF2Studio.App/Controls/AnimatedGifImage.cs`; `TF2Studio.App/App.xaml.cs`; `TF2Studio.App/ViewModels/MainViewModel.cs`, `HudWorkspaceViewModel.cs`, `HudCanvasItemViewModel.cs`, `ElementDetailViewModel.cs`; `TF2Studio.App/Views/HudWorkspaceView.xaml`, `ElementDetailWindow.xaml`
- **Tests & Docs:** `TF2Studio.Tests/Phase11VtfMaterialPreviewTests.cs`; `docs/PROGRESS.md`

### Verificación

- `dotnet build TF2Studio.slnx --no-restore --disable-build-servers -m:1`: **Correcta** — **0 advertencias, 0 errores**.
- `dotnet test TF2Studio.slnx --no-build --disable-build-servers -m:1`: **83/83 pruebas superadas** (`0` fallidas, `0` omitidas), incluyendo decodificación `.vmt`→`.vtf` real desde `tf2_misc_dir.vpk` / `tf2_textures_dir.vpk`.





