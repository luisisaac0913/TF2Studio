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

---

## Rama `feat/editar-en-detalle` (Parte 3) — Traductor UTF-16 LE de tokens TF2 y superposición sobre texturas reales (Completada)

- [x] **Traductor automático de tokens de TF2 (`Tf2LocalizationService` en `TF2Studio.HUD`):**
  - Lector KeyValues streaming optimizado para archivos **UTF-16 LE** (`Encoding.Unicode`), cargando `tf/resource/tf_spanish.txt` con respaldo en `tf_english.txt` (en disco o desde `tf2_misc_dir.vpk`) y caché en memoria.
  - Limpieza de aceleradores `&` simples (`&Aceptar` → `Aceptar`) y conversión de `\n` en saltos de línea para `DisplayLabel`, manteniendo sin cambios el diccionario y el `#token` original en el archivo `.res` salvo edición manual del usuario.
- [x] **Combinación de texturas reales `.vmt`/`.vtf` con contenido simulado (`ElementDetailWindow`, `ElementDetailViewModel`):**
  - Contenedores dinámicos de C++ (`FriendsContainer`, `EventPromo`, `backpack_panel`, `store_panel`, etc.) conservan visible su textura/borde `.vtf` real de fondo y superponen suavemente las tarjetas simuladas semitransparentes encima cuando no hay múltiples subcontroles reales en el `.res`.

### Archivos agregados/actualizados

- **HUD:** `TF2Studio.HUD/Localization/Tf2LocalizationService.cs`
- **App:** `TF2Studio.App/App.xaml.cs`; `TF2Studio.App/ViewModels/MainViewModel.cs`, `HudWorkspaceViewModel.cs`, `HudCanvasItemViewModel.cs`, `ElementDetailViewModel.cs`; `TF2Studio.App/Views/ElementDetailWindow.xaml`
- **Tests & Docs:** `TF2Studio.Tests/Phase12LocalizationAndOverlayTests.cs`; `docs/PROGRESS.md`

### Verificación

- `dotnet build TF2Studio.slnx --no-restore --disable-build-servers -m:1`: **Correcta** — **0 advertencias, 0 errores**.
- `dotnet test TF2Studio.slnx --no-build --disable-build-servers -m:1`: **86/86 pruebas superadas** (`0` fallidas, `0` omitidas), incluyendo validación contra archivos reales de localización TF2.

---

## Rama `feat/editar-en-detalle` (Pulido final) — Variables `%...%`, offset padre→hijo y limpieza de Marcador/Clase (Completada)

- [x] **Sustitución de variables dinámicas `%...%` solo en vista previa (`Tf2LocalizationService`):**
  - Reemplazo automático en `DisplayLabel` (`%HEALTH%` / `%MAXHEALTH%` → `125`, `%AMMO%` → `6`, `%AMMOINRESERVE%` → `32`, `%METAL%` → `200`, `%CHARGE%` → `100%`, `%LOADOUTCLASS%` → `SCOUT`, `%blueteamplayercount%` / `%redteamplayercount%` → `12`, `%playername%` → `Jugador`, `%server%` → `Servidor TF2`, `%numScout%`..`%numSpy%` → `1`, `%waitingtoplay%` / `%spectators%` → `0`) preservando el `%...%` original en `Model.LabelText` y `.res`.
- [x] **Posicionamiento relativo a contenedores padre (`HudScreenParser`, `HudCanvasItemViewModel`, `HudWorkspaceViewModel`, `ElementDetailViewModel`):**
  - Detección de contenedores hermanos (`HudPlayerHealth`, `scores`) y contenedores de `scripts/hudlayout.res` (`HudWeaponAmmo`, `HudMedicCharge`) mediante `ParentOffsetX` / `ParentOffsetY` para ubicar cruz/salud, munición, carga y marcador dentro de su panel.
  - Sincronización bidireccional (`SyncChildrenOffsetFromContainer` y `CommitBoundsToModel`) al arrastrar, editar en inspector, usar `Editar en detalle` o Deshacer/Rehacer, manteniendo coherentes las coordenadas relativas al guardar el `.res`.
- [x] **Limpieza de `Marcador` y `Clase` (`HudWorkspaceView.xaml`, `HudCanvasItemViewModel`, `HudControlDisplayNames`):**
  - Fondo sutil oscuro sin etiqueta suelta para controles `SectionedListPanel` / `ListPanel` (`BluePlayerList`, `RedPlayerList`).
  - Respeto de `textAlignment` (`west` / `east` / `center`) y uso de `DisplayLabel` traducido dentro de botones (`CancelButton`, `EditLoadoutButton`) en `classselection.res`.

### Archivos agregados/actualizados

- **HUD:** `TF2Studio.HUD/Localization/Tf2LocalizationService.cs`; `TF2Studio.HUD/Models/HudVisualElement.cs`; `TF2Studio.HUD/Screens/HudScreenParser.cs`, `HudControlDisplayNames.cs`
- **App:** `TF2Studio.App/ViewModels/HudCanvasItemViewModel.cs`, `HudWorkspaceViewModel.cs`, `ElementDetailViewModel.cs`; `TF2Studio.App/Views/HudWorkspaceView.xaml`
- **Tests & Docs:** `TF2Studio.Tests/Phase13LayoutAndVariablesTests.cs`; `docs/PROGRESS.md`

### Verificación

- `dotnet build TF2Studio.slnx --no-restore --disable-build-servers -m:1`: **Correcta** — **0 advertencias, 0 errores**.
- `dotnet test TF2Studio.slnx --no-build --disable-build-servers -m:1`: **112/112 pruebas superadas** (`0` fallidas, `0` omitidas).

---

## Rama `feat/editar-en-detalle` (Navegación de lienzo y elementos `"visible" "0"`) (Completada)

- [x] **Zoom y Pan del lienzo (`HudCanvasViewportState`, `CanvasViewportBehavior`, `HudWorkspaceViewModel`, `HudWorkspaceView.xaml`):**
  - Zoom de `50%` a `300%` con rueda del ratón y botones `-`, `100%` (restablece zoom/pan) y `+` en la cabecera del lienzo.
  - Pan libre arrastrando con botón derecho (`> 4 px`) o botón central dentro del contenedor `ClipToBounds="True"` con `RenderTransformOrigin="0.5,0.5"` (`ScaleTransform` + `TranslateTransform`) y cursor `SizeAll`, conservando intacto el menú contextual al hacer clic derecho sin arrastre (`<= 4 px`).
- [x] **Vista previa atenuada para controles `"visible" "0"` (`HudPreviewVisibilityPolicy`, `HudCanvasItemViewModel`):**
  - Pantallas sin elementos visibles por defecto o con controles clave ocultos (`AmmoInClip`, `AmmoInReserve`, `WaitingForPlayersLabel`, `OvertimeLabel`, etc.) se muestran automáticamente al `60%` de opacidad con insignia discreta `"visible 0"`, sin alterar `"visible" "0"` en `.res` ni marcar el proyecto como modificado.

### Archivos agregados/actualizados

- **HUD:** `TF2Studio.HUD/Layout/HudCanvasViewportState.cs`; `TF2Studio.HUD/Screens/HudPreviewVisibilityPolicy.cs`
- **App:** `TF2Studio.App/Behaviors/CanvasViewportBehavior.cs`; `TF2Studio.App/ViewModels/HudCanvasItemViewModel.cs`, `HudWorkspaceViewModel.cs`; `TF2Studio.App/Views/HudWorkspaceView.xaml`
- **Tests & Docs:** `TF2Studio.Tests/Phase14ViewportAndHiddenPreviewTests.cs`; `docs/PROGRESS.md`

### Verificación

- `dotnet build TF2Studio.slnx --no-restore --disable-build-servers -m:1`: **Correcta** — **0 advertencias, 0 errores**.
- `dotnet test TF2Studio.slnx --no-build --disable-build-servers -m:1`: **120/120 pruebas superadas** (`0` fallidas, `0` omitidas).

---

## Rama `feat/editar-en-detalle` (Correcciones de `scoreboard.res`, imágenes VGUI, bordes 9-slice y contenedores) (Completada)

- [x] **Reemplazo real de `"image"` en controles (`RedTeamImage`) y nombres VGUI seguros (`HudScreenService`, `HudScreenParser`, `ElementDetailViewModel`, `ElementDetailWindow.xaml`):**
  - Sanitización estricta de nombres importados (`SanitizeFileName`) a ASCII minúsculas sin espacios ni acentos para `.vmt`/`.vtf`.
  - Nuevo control **"Imagen del elemento (PNG → .vtf)"** en `Editar en detalle...` (`PickElementImageCommand`, `ClearElementImageCommand`) que escribe `"image"` relativo a `materials/vgui/` (sin prefijo `materials/vgui/` ni extensión `.vtf`), actualiza `teambg_2`/`teambg_3` si existen y activa `"scaleImage" "1"` para que TF2 escale la textura al tamaño del panel.
  - Orden de dibujo corregido en `HudWorkspaceView.xaml` y `ElementDetailWindow.xaml`: el borde se renderiza **detrás** de `"image"`, coincidiendo con VGUI de Source.
- [x] **Desoverlap y alineación de estadísticas inferiores en `scoreboard.res` (`ClientSchemeService`, `HudScreenParser`, `HudPreviewVisibilityPolicy`, `HudCanvasItemViewModel`):**
  - Prioridad de bloques de fuente `"1" ?? "2" ?? "3"` en `ClientSchemeService.ResolveFontMetadata` (`ScoreboardVerySmall` usa `tall "8"` acorde al lienzo proporcional `854x480`).
  - Lectura y aplicación de `textAlignment` en subelementos (`PreviewSubElements`), ocultamiento de la etiqueta de respaldo `"scoreinfo"` sobre el contenedor padre `scores` y supresión de vista previa superpuesta de `LocalPlayerDuelStatsPanel` cuando `LocalPlayerStatsPanel` está visible (conservándolo accesible con el toggle de elementos ocultos).
- [x] **Bordes 9-slice con `scalable_image` (`ClientSchemeService`, `Tf2TextureCacheService`, `HudCanvasItemViewModel`, `ElementDetailViewModel`):**
  - `BorderPreviewInfo` incorpora `IsScalableImage`, `SrcCornerWidth/Height` y `DrawCornerWidth/Height` (`"backgroundtype" "2"` en bordes PNG custom).
  - `Tf2TextureCacheService.ResolveNineSliceBorder` y `RenderNineSliceBorder` ensamblan los 9 cuadrantes sin estirar las esquinas, acotando `srcCornerW/H` y `targetW/H` para evitar excepciones en texturas o controles pequeños.
- [x] **Vista previa compuesta de contenedores padre en `Editar en detalle` (`ElementDetailViewModel`, `ElementDetailWindow.xaml`):**
  - Los contenedores padre (`scores`, `HudPlayerHealth`) muestran sus controles hijos reales (`ContainerChildItems`) en lugar de una etiqueta/simulación vacía al abrir `Editar en detalle...`.

### Archivos agregados/actualizados

- **HUD:** `TF2Studio.HUD/Services/HudScreenService.cs`; `TF2Studio.HUD/Models/HudVisualElement.cs`; `TF2Studio.HUD/Screens/HudScreenParser.cs`, `HudPreviewVisibilityPolicy.cs`; `TF2Studio.HUD/Scheme/ClientSchemeService.cs`
- **App:** `TF2Studio.App/Services/Tf2TextureCacheService.cs`; `TF2Studio.App/ViewModels/HudCanvasItemViewModel.cs`, `HudWorkspaceViewModel.cs`, `ElementDetailViewModel.cs`; `TF2Studio.App/Views/HudWorkspaceView.xaml`, `ElementDetailWindow.xaml`
- **Tests & Docs:** `TF2Studio.Tests/Phase15ScoreboardAndImageFixesTests.cs`; `docs/PROGRESS.md`

### Verificación

- `dotnet build TF2Studio.slnx --no-restore --disable-build-servers -m:1`: **Correcta** — **0 advertencias, 0 errores**.
- `dotnet test TF2Studio.slnx --no-build --disable-build-servers -m:1`: **124/124 pruebas superadas** (`0` fallidas, `0` omitidas).

---

## Rama `feat/editar-en-detalle` (Contenedores de `scripts/hudlayout.res` y compatibilidad `sv_pure 1`) (Completada)

- [x] **Sincronización de contenedores `scripts/hudlayout.res` (`HudWeaponAmmo`, `HudMedicCharge`) y `HudPlayerHealth` (`HudScreenParser`, `HudScreenService`, `HudWorkspaceViewModel`, `HudCanvasItemViewModel`):**
  - Al cargar `hudammoweapons.res` o `hudmediccharge.res`, `HudScreenParser` vincula su contenedor en `scripts/hudlayout.res` (`HudScreenDocument.HudLayoutContainer` / `HudLayoutDocument`) y lo expone en el lienzo para poder arrastrarlo en bloque.
  - `SyncElementToVdf` y `SyncHudLayoutContainer` sincronizan las coordenadas de controles movidos actualizando también sus claves existentes `xpos_minmode` / `ypos_minmode` con el mismo `deltaX` / `deltaY` (sin crear claves `*_minmode` nuevas donde no existían).
  - `ComputeEnclosingContainerRect` y `SyncExistingContainerMinmodeSize` contemplan las coordenadas y tamaños `*_minmode` de los hijos y `wide_minmode` / `tall_minmode` del contenedor si ya existen, garantizando que ningún control (`HudWeaponAmmoBG`, `AmmoInClip`, `AmmoInReserve`, `AmmoNoClip`) quede recortado fuera de `[0..wide, 0..tall]` ni en modo normal ni en `cl_hud_minmode 1`.
  - Guardado automático de `scripts/hudlayout.res` en `HudScreenService.SaveScreenAsync` y acción contextual **"Seleccionar panel contenedor completo"** (`SelectParentContainerCommand`) para mover grupos como `HudPlayerHealth` (`125` + cruz) sin desfasar hijos.
- [x] **Restricción a límites `854×480` solo en edición (`VguiLayoutResolver.ClampBoundsToCanvas`, `HudCanvasItemViewModel.CommitBoundsToModel`, `ElementDetailViewModel`, `HitboxInteractionBehavior`):**
  - Los elementos arrastrados o confirmados desde el editor se acotan a `854×480` sin alterar jamás cargas de `.res` de solo lectura.
- [x] **Actualización/reescalado en vivo de `PreviewSubElements` al redimensionar (`HudScreenParser`, `HudCanvasItemViewModel`):**
  - `HudScreenParser.PopulateSubElements` se expone para recalcular subcontroles proporcionales (`p0.5`, `f6`, `cs-0.5`, `rs1-2`, etc. en paneles como `TopBar` de `matchmakingdashboard.res`) al instante con el tamaño actual del padre.
  - `HudSubElementRenderItem` pasa a ser `ObservableObject` (`X`, `Y`, `Width`, `Height`, `BorderImageSource` observables) y `HudCanvasItemViewModel` actualiza los subelementos en tiempo real en `OnCanvasWidthChanged` / `OnCanvasHeightChanged`, `SyncFromModel` y `CommitBoundsToModel`.
- [x] **Compatibilidad con servidores Valve (`sv_pure 1`) en `materials/vgui/replay/thumbnails/` (`HudScreenService`, `VdfNode`):**
  - `ImportMediaAssetAsync` exporta los `.vmt`/`.vtf` a `materials/vgui/replay/thumbnails/` con `$basetexture` `vgui/replay/thumbnails/...`.
  - `ExportHudAsync` e `InstallToCustomAsync` migran automáticamente texturas y referencias heredadas de `tf2studio/` a `replay/thumbnails/`, y `SyncElementToVdf` limpia propiedades `"fieldName"` duplicadas (como `"BlueTeamImage"` dentro de `RedTeamImage`).

### Archivos agregados/actualizados

- **HUD:** `TF2Studio.HUD/Vdf/VdfNode.cs`; `TF2Studio.HUD/Models/HudVisualElement.cs`, `HudScreenDocument.cs`; `TF2Studio.HUD/Layout/VguiLayoutResolver.cs`; `TF2Studio.HUD/Screens/HudControlDisplayNames.cs`, `HudPreviewVisibilityPolicy.cs`, `HudScreenParser.cs`; `TF2Studio.HUD/Services/HudScreenService.cs`
- **App:** `TF2Studio.App/Behaviors/HitboxInteractionBehavior.cs`; `TF2Studio.App/ViewModels/HudCanvasItemViewModel.cs`, `HudWorkspaceViewModel.cs`, `ElementDetailViewModel.cs`; `TF2Studio.App/Views/HudWorkspaceView.xaml`
- **Tests & Docs:** `TF2Studio.Tests/Phase16HudLayoutAndSvPureTests.cs`, `Phase15ScoreboardAndImageFixesTests.cs`, `Phase65EditorPolishTests.cs`, `VtfMaterialTests.cs`; `docs/PROGRESS.md`

### Verificación

- `TF2Studio.App\Views\HudWorkspaceView.xaml`: UTF-8 con BOM verificado (`BOM=True`).
- `dotnet build TF2Studio.slnx --no-restore --disable-build-servers -m:1`: **Correcta** — **0 advertencias, 0 errores**.
- `dotnet test TF2Studio.slnx --no-build --disable-build-servers -m:1`: **131/131 pruebas superadas** (`0` fallidas, `0` omitidas).

---

## Rama `feat/editar-en-detalle` (Ajustes finales: contenedores raíz bloqueados, ocultamiento real en TF2 e hijos de `TopBar`) (Completada)

- [x] **Bloqueo y ocultamiento en el editor de contenedores raíz de pantalla (`HudVisualElement.IsRootScreenLocked`, `HudScreenParser`, `HitboxInteractionBehavior`, `HudCanvasItemViewModel`, `HudPreviewVisibilityPolicy.ShouldIncludeInEditorCanvas`, `HudWorkspaceViewModel`, `HudWorkspaceView.xaml`, `ElementDetailWindow.xaml`):**
  - Los paneles raíz de pantalla completa (`MainMenuOverride`, `class`, `store_panel`, `backpack_panel`, `class_loadout_panel`, `MMDashboard`, `ClientScoreBoard`, `HudPlayerStatus`) permanecen en `HudScreenDocument.Elements` para conservar su bloque VDF intacto al guardar, pero `HudPreviewVisibilityPolicy.ShouldIncludeInEditorCanvas` los filtra al poblar `CanvasItems` (y las capas) en `HudWorkspaceViewModel.LoadScreenAsync`, impidiendo seleccionarlos, ocultarlos, borrarlos o desmarcar su visibilidad desde el lienzo; como respaldo mantienen `IsRootScreenLocked = true` y `CanvasZPos = -1000`.
  - Los subcontenedores movibles (`HudWeaponAmmo`, `HudMedicCharge`, `HudPlayerHealth`, `scores`, `TopBar`) siguen cargándose y editándose con normalidad en el lienzo.
- [x] **Diagnóstico del recorte en `RankPanel` / `RankBorder` (`mainmenuoverride.res` + `pvprankpanel.res`):**
  - Documentada la causa del recorte horizontal inferior del nombre (`ISSAC`): en `Prueba2`, `RankPanel` (`CPvPRankPanel`) fue redimensionado a `258×55` (original: `320×100`), haciendo que su hijo interno `BGPanel` (`ypos "20"`, `tall "f40"`) en `pvprankpanel.res` quede con `tall = 55 - 40 = 15`, recortando el `NameLabel` (`ypos "5"`, `tall "20"`, `HudFontSmallishBold`).
- [x] **Ocultamiento real en TF2 para controles nativos, indicador punteado y aislamiento en contenedores (`HudVisualElement.IsHiddenByUser`, `HudScreenParser`, `HudPreviewVisibilityPolicy`, `HudUndoActions`, `HudWorkspaceViewModel`, `HudCanvasItemViewModel`, `HudWorkspaceView.xaml`):**
  - Al ocultar/eliminar un control nativo (`Eliminar elemento`, `Mostrar / Ocultar`, checkbox `Visible en el HUD` o detalle), se escriben en VDF `"visible" "0"`, `"enabled" "0"`, `"alpha" "0"`, `"wide" "0"`, `"tall" "0"` y `"xpos" "9999"` (con respaldo `"tf2studio_hidden"` / `"tf2studio_restore_bounds"`), conservando sus dimensiones/posición reales en memoria y en Undo (`Ctrl+Z`) y haciéndolo desaparecer de inmediato del lienzo cuando `Ver → Elementos ocultos` está apagado.
  - En `HudScreenParser` (`ComputeEnclosingContainerRect`, `SyncHudLayoutContainer`, `SyncExistingContainerMinmodeSize`, `RebaseChildrenToContainer`), los hijos con `IsHiddenByUser`, `tf2studio_hidden "1"`, `xpos >= 9000` o `0×0` oculto son ignorados por completo para no expandir/mover `HudPlayerHealth`, `HudWeaponAmmo`, `HudMedicCharge`, `scores` ni `TopBar` ni recibir rebase de coordenadas; además, `BuildElement` y `ParseFile` sanean contenedores que quedaran previamente corruptos (`wide > 2000` o `xpos < -2000`) cuando existe `tf2studio_hidden "1"` para no seguir propagando cotas corruptas.
  - Cuando un elemento oculto (`!Model.Visible`, `Model.IsHiddenByUser`, o `Alpha == 0`) se muestra en el lienzo (por vista previa atenuada o `Ver → Elementos ocultos`), se garantiza un hitbox clickeable mínimo de `20×20` y se dibuja un borde punteado colorido con insignia acorde (`#F59E0B` ámbar para nativos `visible "0"`, `#F43F5E` magenta/coral para ocultados por el usuario).
- [x] **Hijos editables dentro de `TopBar` en `matchmakingdashboard.res` (`HudScreenParser`, `VguiLayoutResolver`, `HudControlDisplayNames`):**
  - `TopBar` actúa como `IsParentContainer = true` (`!IsRootScreenLocked`), promoviendo sus hijos (`Gradient`, `BGPanel`, `OuterShadow`, `ToggleChatButton`, `PartySlot0..5`, `QueueContainer`, `JoinPartyLobbyContainer`, `QuitButton`, `DisconnectButton`, `ResumeButton`, `FindAGameButton`) a elementos `HudVisualElement` independientes editables en el lienzo, y soportando `cs`/`rs` con offset (`rs1-31`, `rs1-6`) y tamaños ortogonales (`o1`) en `VguiLayoutResolver`.

### Archivos agregados/actualizados

- **HUD:** `TF2Studio.HUD/Models/HudVisualElement.cs`; `TF2Studio.HUD/Layout/VguiLayoutResolver.cs`; `TF2Studio.HUD/Screens/HudScreenParser.cs`, `HudPreviewVisibilityPolicy.cs`, `HudControlDisplayNames.cs`
- **App:** `TF2Studio.App/Behaviors/HitboxInteractionBehavior.cs`; `TF2Studio.App/ViewModels/HudCanvasItemViewModel.cs`, `HudUndoActions.cs`, `HudWorkspaceViewModel.cs`, `ElementDetailViewModel.cs`; `TF2Studio.App/Views/HudWorkspaceView.xaml`, `ElementDetailWindow.xaml`
- **Tests & Docs:** `TF2Studio.Tests/Phase17LockHideAndTopBarTests.cs`, `Phase16HudLayoutAndSvPureTests.cs`; `docs/PROGRESS.md`

### Verificación

- `TF2Studio.App\Views\HudWorkspaceView.xaml` y `ElementDetailWindow.xaml`: UTF-8 con BOM verificado (`BOM=True`).
- `dotnet build TF2Studio.slnx --no-restore --disable-build-servers -m:1`: **Correcta** — **0 advertencias, 0 errores**.
- `dotnet test TF2Studio.slnx --no-build --disable-build-servers -m:1`: **151/151 pruebas superadas** (`0` fallidas, `0` omitidas).

---

## Rama `feat/proyecto-extras` — Menú Proyecto (Sonidos, Viewmodels transparentes, Clases y CFG) (Completada)

- [x] **Modelos e interfaces (`ProjectExtrasConfig`, `StudioProject.Extras`, `IAudioPreviewService`, `IFilePickerService`, `IDialogService`):**
  - Agregada propiedad opcional `ProjectExtrasConfig? Extras` en `.tf2studio.json` (retrocompatible con proyectos previos sin `extras`), cubriendo `HitsoundSettings`, `ViewmodelExtrasSettings`, `ClassConfigSettings` (las 9 clases `scout`..`spy`) y `GameplayExtrasSettings`.
- [x] **Audio Source Engine (`Tf2AudioAssetService` + `WaveAudioPreviewService`):**
  - Inspección real de cabecera `RIFF`/`WAVE` (PCM 16-bit a `44100`/`22050`/`11025` Hz mono o estéreo), rechazo explícito de archivos comprimidos (MP3 renombrado/OGG/FLAC), conversión automática en C# puro de WAV 8/24/32-bit o distinta frecuencia hacia WAV PCM 16-bit 44100 Hz en `sound/ui/hitsound.wav` y `killsound.wav` (autoactivando `HitsoundEnabled = true` / `KillsoundEnabled = true` al importar), y vista previa `▶ Escuchar` en memoria con `SoundPlayer` deteniéndose automáticamente (`Stop()`) al cerrar o cancelar `ProjectExtrasWindow`.
- [x] **Viewmodels Transparentes en `sv_pure 1` y prioridad CFG (`TransparentViewmodelService`, `VdfBlockNode.RemoveBlock`, `HudScreenService`, `ExportHudViewModel`):**
  - Generación de textura normal plana `#8080FF` (`tf2studio_refract.vtf`) y material `"Refract"` (`"$refracttint" "[1 1 1]"`, `"$refractamount" "0.0"`, `"$bluramount" "0"`, `"$forcerefract" "1"`, `"$ignorez" "1"`, `"$translucent" "1"`, `"$vertexalpha" "1"`, `"$alpha"` = `1.0 - opacity` en invariant culture y `"$normalmap" "vgui/replay/thumbnails/tf2studio_refract"`) en `materials/vgui/replay/thumbnails/`, e inyección/limpieza reversible de `"TF2StudioTransparentViewmodel"` en `scripts/hudlayout.res` con `"alpha" "255"` (evitando doble multiplicación) y sincronizando también `HudLayoutDocument` en memoria cuando hay pantallas vinculadas abiertas (*Munición*, *Carga Medic*).
  - Al instalar en `tf/custom/`, `HudScreenService.InspectAutoexecConflicts` y `ExportHudViewModel` detectan si existe `tf/cfg/autoexec.cfg` u otro `tf/custom/*/cfg/autoexec.cfg` con prioridad, ofreciendo agregar limpiamente `exec tf2studio_autoexec` delimitado con respaldo `.bak` o mostrando advertencia en estado/resumen.
- [x] **Generador CFG no destructivo (`Tf2CfgGeneratorService`):**
  - Generación de `cfg/tf2studio_base.cfg` (sensibilidad global, `zoom_sensitivity_ratio`, `m_rawinput`, `viewmodel_fov` 54–180, `tf_use_min_viewmodels`, `r_drawviewmodel`, `fov_desired`, `cl_hud_minmode`, `tf_dingaling*`, `hud_combattext*`, `hud_fastswitch`, `cl_autoreload` y `mat_motion_blur_*`/`mat_disable_bloom`), `cfg/tf2studio_autoexec.cfg`, y bloques delimitados (`// >>> TF2Studio Start` .. `// <<< TF2Studio End`) en `cfg/autoexec.cfg` y los 9 archivos `<clase>.cfg` (`exec tf2studio_base` al inicio para evitar sensibilidad pegada entre clases, preservando binds/configs previos del usuario).
- [x] **UI MVVM y Empaquetado (`HudWorkspaceView.xaml`, `ProjectExtrasWindow.xaml`, `HudScreenService`):**
  - Menú **Proyecto** a la derecha de **Herramientas**, ventana modal de 4 pestañas (`ProjectExtrasViewModel` + `ProjectExtrasWindow`, con `ComboBox` usando el estilo de `WPF-UI`, slider `54–150` + caja numérica `54–180` para `viewmodel_fov` global y por clase, y `<TextBlock Text="..." />` dentro de los `CheckBox` para mostrar literales con guiones bajos `_`), advertencia WAV en `ValidateHudForExportAsync`, y copia completa de `cfg/` y `sound/` junto con `resource/`, `scripts/` y `materials/` en `ExportHudAsync` e `InstallToCustomAsync`.

### Archivos agregados/actualizados

- **Core & Application:** `TF2Studio.Core/Entities/ProjectExtrasConfig.cs`, `StudioProject.cs`; `TF2Studio.Application/Interfaces/IAudioPreviewService.cs`, `IFilePickerService.cs`, `IDialogService.cs`
- **HUD:** `TF2Studio.HUD/Services/Tf2AudioAssetService.cs`, `TransparentViewmodelService.cs`, `Tf2CfgGeneratorService.cs`, `HudScreenService.cs`; `TF2Studio.HUD/Vdf/VdfNode.cs`
- **App:** `TF2Studio.App/Services/WaveAudioPreviewService.cs`, `WpfFilePickerService.cs`, `WpfDialogService.cs`; `TF2Studio.App/ViewModels/ProjectExtrasViewModel.cs`, `HudWorkspaceViewModel.cs`, `MainViewModel.cs`; `TF2Studio.App/Views/ProjectExtrasWindow.xaml(.cs)`, `HudWorkspaceView.xaml`; `TF2Studio.App/App.xaml.cs`
- **Tests & Docs:** `TF2Studio.Tests/Phase18ProjectExtrasTests.cs`; `docs/PROGRESS.md`

### Verificación

- `TF2Studio.App\Views\HudWorkspaceView.xaml` y `ProjectExtrasWindow.xaml`: UTF-8 con BOM verificado (`BOM=True`).
- `dotnet build TF2Studio.slnx --no-restore --disable-build-servers -m:1`: **Correcta** — **0 advertencias, 0 errores**.
- `dotnet test TF2Studio.slnx --no-build --disable-build-servers -m:1`: **155/155 pruebas superadas** (`0` fallidas, `0` omitidas).

---

## Fase 19 — UX, Capas, Guías Magnéticas y Vista Previa Minmode (`feat/ux-capas-y-guias`)

Implementación completa de la Rama 1 de `docs/PLAN_SIGUIENTE_NIVEL.md` (5 bloques + ajustes solicitados):

- [x] **Arranque, rutas seguras, recientes e instalación directa (`ProjectValidator`, `DuplicateProjectUseCase`, `CreateProjectViewModel`, `HomeViewModel`, `HomeView`, `HudWorkspaceViewModel`, `HudWorkspaceView`):**
  - La carpeta predeterminada para nuevos proyectos ahora es `Documentos\TF2Studio\` (`ProjectValidator.GetDefaultProjectsDirectory` + `ResolveSafeProjectsDirectory`), rechazando rutas temporales (`%TEMP%`) tanto al iniciar como al restaurar preferencias guardadas.
  - Menú `...` en tarjetas de proyectos recientes (`HomeView`) ampliado con **Abrir carpeta**, **Duplicar proyecto** (`DuplicateProjectUseCase`, clonando carpeta sin `.bak`/`.tmp`/`Backups` y registrando copia con nuevo `Id` y sufijo `_Copia`) y **Quitar de la lista** (`IRecentProjectsStore.RemoveAsync` sin borrar archivos en disco).
  - Botón directo **Instalar en TF2** (`InstallToTf2DirectCommand`) en la barra superior de `HudWorkspaceView` junto a **Guardar**: si `HasUnsavedChanges == true`, guarda automáticamente primero mediante `SaveCoreAsync` antes de copiar a `tf/custom/`.
- [x] **Panel de Capas (`LayerItems`, `HudWorkspaceView`):**
  - Panel izquierdo superior convertido en `TabControl` con pestañas **Elementos** y **Capas**, lista filtrable (`LayerSearchText`) ordenada por `CanvasZPos` descendente, sincronización bidireccional con `SelectedElement`, badge de tipo (`Contenedor` / `Control`) y botón rápido de visibilidad por fila.
- [x] **Limpieza visual y tokens (`HudPreviewVisibilityPolicy`, `Tf2LocalizationService`, `HudControlDisplayNames`):**
  - Separación entre `Ver → Overlays y tooltips contextuales` (apagado por defecto; oculta `Explanation*`, `MVMUpgrade*`, `MvMScoreboard`, `mouseOverItemPanel`, `ClassHighlightPanel`, `NotificationsPresentPanel`, `armory_panel`, `TooltipPanel`, `RankTooltipPanel`, mostrándose si se activa la opción o se selecciona desde **Capas**) y `Ver → Elementos ocultos`.
  - Tokens de vista previa completados (`%EXPLANATIONNUMBER%` → `"1"`, `%attriblist%` → `"+15% vel. movimiento"`, `%taunt%` → `"G"`) y nombres amigables en español para controles y overlays (`Rareza`, `Ordenar por`, `Buscar artículo...`, etc.).
- [x] **Fidelidad `pin_to_sibling` y `Ver → Modo compacto (cl_hud_minmode)` (`VguiLayoutResolver`, `HudScreenParser`, `HudScreenService`, `HudVisualElement`, `HudCanvasItemViewModel`):**
  - Índices de esquinas Valve Source corregidos (`4=CENTER_TOP`, `5=CENTER_RIGHT`, `6=CENTER_BOTTOM`, `7=CENTER_LEFT`) y resolución topológica DFS de cadenas `pin_to_sibling` con protección ante ciclos.
  - Vista previa en vivo `IsMinmodePreview`: al mover o redimensionar con `IsMinmodePreview == true`, se editan únicamente las claves `*_minmode` (`xpos_minmode`, `ypos_minmode`, `wide_minmode`, `tall_minmode`) sin alterar las coordenadas normales `xpos`/`ypos`, y al desactivar el modo compacto se recalculan las posiciones normales.
- [x] **Guías magnéticas (`SnapGuideCalculator`, `HitboxInteractionBehavior`, `HudWorkspaceViewModel`, `HudWorkspaceView`):**
  - Calculador puro `net10.0` (`DefaultSnapThreshold = 4.0`) contra centro del lienzo (`427, 240`), bordes (`0..854`, `0..480`) y elementos visibles (`!IsVisibleOnCanvas` excluidos; el contenedor padre propio se excluye al arrastrar un hijo).
  - Desactivable temporalmente manteniendo `Alt` o desde `Ver → Ajustar a guías`, con líneas guía cian discontinuas (`ActiveSnapLines`) renderizadas sobre el lienzo.

### Archivos agregados/actualizados

- **Core & Application:** `TF2Studio.Core/Validation/ProjectValidator.cs`; `TF2Studio.Application/UseCases/DuplicateProjectUseCase.cs`; `TF2Studio.Infrastructure/DependencyInjection/InfrastructureServiceCollectionExtensions.cs`
- **HUD:** `TF2Studio.HUD/Layout/SnapGuideCalculator.cs`, `VguiLayoutResolver.cs`; `TF2Studio.HUD/Localization/Tf2LocalizationService.cs`; `TF2Studio.HUD/Models/HudScreenDocument.cs`, `HudVisualElement.cs`; `TF2Studio.HUD/Screens/HudControlDisplayNames.cs`, `HudPreviewVisibilityPolicy.cs`, `HudScreenParser.cs`; `TF2Studio.HUD/Services/HudScreenService.cs`
- **App:** `TF2Studio.App/Behaviors/HitboxInteractionBehavior.cs`; `TF2Studio.App/ViewModels/CreateProjectViewModel.cs`, `HomeViewModel.cs`, `HudCanvasItemViewModel.cs`, `HudWorkspaceViewModel.cs`; `TF2Studio.App/Views/HomeView.xaml`, `HudWorkspaceView.xaml`
- **Tests & Docs:** `TF2Studio.Tests/Phase19UxLayersAndGuidesTests.cs`; `docs/PROGRESS.md`

### Verificación

- `TF2Studio.App\Views\HomeView.xaml` y `HudWorkspaceView.xaml`: UTF-8 con BOM verificado (`BOM=True`).
- `dotnet build TF2Studio.slnx --no-restore --disable-build-servers -m:1`: **Correcta** — **0 advertencias, 0 errores**.
- `dotnet test TF2Studio.slnx --no-build --disable-build-servers -m:1`: **167/167 pruebas superadas** (`0` fallidas, `0` omitidas).

---

## Fase 20 — Nuevas Pantallas En Partida y Editor Global `ClientScheme.res` (`feat/nuevas-pantallas-hud`)

Implementación completa de la Rama 2 de `docs/PLAN_SIGUIENTE_NIVEL.md`:

- [x] **Nuevas pantallas *En partida* (`HudScreenCatalog`, `HudScreenParser`, `HudScreenService`, `VdfNode`):**
  - **Números de daño** (`resource/ui/huddamageaccount.res`, `CDamageAccountPanel`): vista previa dedicada (`-90` / `+25`) sin escribir `xpos`/`labelText` sintéticos en el `.res`, editando `PositiveColor`, `NegativeColor`, `delta_lifetime`, `delta_item_font`, `delta_item_font_big`, `text_x`, `text_y` y `delta_item_end_y` desde el inspector.
  - **Medidor de ítem / clase** (`resource/ui/huditemeffectmeter.res` + `HudItemEffectMeter` en `scripts/hudlayout.res`): evita duplicar el bloque en el lienzo y mantiene sincronizado tanto `scripts/hudlayout.res` como el `.res` local.
  - **Target ID (Al apuntar)** (`resource/ui/targetid.res` + `CMainTargetID` en `scripts/hudlayout.res`): vista previa visible en lienzo respetando `"visible" "0"` en VDF.
  - **Killfeed (Registro de bajas)** (`HudDeathNotice` dentro de `scripts/hudlayout.res`, vista virtual dedicada vía `HudScreenDefinition.TargetBlockName`): edición directa de posición/tamaño, `MaxDeathNotices`, `LineHeight`, `LineSpacing`, `CornerRadius`/`CornerGap`, `RightJustify`, `TextFont` y colores (`BaseBackgroundColor`, `LocalBackgroundColor`, `TeamBlue`, `TeamRed`) con filas simuladas en vivo.
  - **Panel de muerte y Salud de espectador** (`resource/ui/freezepanel_basic.res` + `resource/ui/spectatorguihealth.res`): `VdfBlockNode.FindBlock` ahora prioriza `[$WIN32]` sobre `[$X360]` (`FreezePanelBase [$WIN32]` promovido y `FreezePanel` bloqueado como raíz), con tokens y nombres en español actualizados.
- [x] **Guardado seguro sobre `scripts/hudlayout.res` compartido (`HudScreenParser.MergeBlockIntoDocument`, `HudScreenService.SaveMergedHudLayoutBlockAsync`):**
  - Al guardar `Killfeed`, `HudItemEffectMeter`, `CMainTargetID`, `HudWeaponAmmo` o `HudMedicCharge`, se relee la versión vigente de `scripts/hudlayout.res` en disco y se fusiona únicamente el bloque correspondiente para no sobrescribir cambios de otras pantallas ni `TF2StudioTransparentViewmodel`.
- [x] **Editor global de Colores y Fuentes (`ClientSchemeService`, `Tf2FontRegistryService`, `ClientSchemeEditorViewModel`, `ClientSchemeEditorWindow`):**
  - Nueva opción **Herramientas → Colores y Fuentes del HUD...** (`OpenClientSchemeEditorCommand`) con pestañas **Colores** (`ListNamedColors` / `UpdateNamedColor` + selector visual) y **Fuentes** (`ListFonts` / `UpdateFontTallAndWeight`, preservando/escalando subbloques `"1"`..`"5"`).
  - Interfaz en lenguaje 100% natural sin tecnicismos: cabecera explicativa del alcance global, agrupación por categorías (`Textos`, `Fondos y bordes`, `Salud y combate`, `Equipos`; `Salud y Munición`, `Títulos y menús`, `Marcador y detalles`), filtro por defecto para estilos principales (~17 colores y ~12 fuentes útiles con descripción clara) y casilla discreta `Mostrar todos los estilos`, más etiquetas limpias (`Color seleccionado`, `Estilo seleccionado`, `Tipo de letra`, `Tamaño`, `Grosor`).
  - Al aplicar cambios, invalida la caché de `Tf2FontRegistryService`, recarga fuentes del proyecto y refresca inmediatamente todos los `CanvasItems` y el inspector.
- [x] **Diagnóstico `tf/custom/Prueba44/` y correcciones de serialización (`HudScreenParser`):**
  - Inspección de `Prueba44`: balance de llaves/comillas correcto, fuentes válidas en `clientscheme.res` y sin bloques vacíos anómalos; el volcado `crash_tf_win64.exe_20261204010753_1.dmp` ocurrió en `steamclient64.dll+0x18F73E` tras aserción previa en `steamnetworkingsockets`.
  - Correcciones preventivas en `HudScreenParser`: `IsVisualElementBlock` ahora excluye bloques exclusivos de consola (`[$X360]` como `Footer [$X360]` en `classselection.res`) para dejarlos intactos, y al ocultar controles `ModelPanel` (`MenuBG`) se mantienen cotas mínimas `1×1` en lugar de `0×0`.
- [x] **Rediseño de Selector de color (`ColorWheelControl`, `ColorPickerViewModel`, `ColorPickerWindow`, `HudColor`):**
  - Ventana ampliada (`640×590`, redimensionable) con `ScrollViewer` para mostrar completos los deslizadores **Rojo (R)**, **Verde (G)**, **Azul (B)** y **Opacidad / Alfa (A)** sin recorte.
  - Paleta rápida TF2 compacta a la izquierda (únicamente cuadros de color con `ToolTip`) y rueda cromática HSV interactiva en WPF puro a la derecha (`ColorWheelControl` + `Brillo`), sincronizada bidireccionalmente con R/G/B/A, `Formato TF2 (R G B A)` editable y `Hexadecimal (#AARRGGBB)`.

### Archivos agregados/actualizados

- **Application:** `TF2Studio.Application/Interfaces/IDialogService.cs`
- **HUD:** `TF2Studio.HUD/Vdf/VdfNode.cs`; `TF2Studio.HUD/Models/HudScreenDocument.cs`, `HudVisualElement.cs`; `TF2Studio.HUD/Screens/HudScreenCatalog.cs`, `HudScreenParser.cs`, `HudControlDisplayNames.cs`, `HudPreviewVisibilityPolicy.cs`; `TF2Studio.HUD/Localization/Tf2LocalizationService.cs`; `TF2Studio.HUD/Scheme/ClientSchemeService.cs`; `TF2Studio.HUD/Services/HudScreenService.cs`
- **App:** `TF2Studio.App/Controls/ColorWheelControl.cs`; `TF2Studio.App/Services/Tf2FontRegistryService.cs`, `WpfDialogService.cs`; `TF2Studio.App/ViewModels/ClientSchemeEditorViewModel.cs`, `ColorPickerViewModel.cs`, `HudCanvasItemViewModel.cs`, `HudWorkspaceViewModel.cs`; `TF2Studio.App/Views/ClientSchemeEditorWindow.xaml(.cs)`, `ColorPickerWindow.xaml`, `HudWorkspaceView.xaml`
- **Tests & Docs:** `TF2Studio.Tests/Phase20NewScreensAndSchemeTests.cs`, `HudEditorServicesTests.cs`; `docs/PROGRESS.md`

### Verificación

- `TF2Studio.App\Views\ClientSchemeEditorWindow.xaml`, `ColorPickerWindow.xaml` y `HudWorkspaceView.xaml`: UTF-8 con BOM verificado (`BOM=True`) y recursos `{StaticResource ...}` / `{DynamicResource ...}` validados contra `App.xaml` y `Controls.xaml`.
- `dotnet build TF2Studio.slnx --no-restore --disable-build-servers -m:1`: **Correcta** — **0 advertencias, 0 errores**.
- `dotnet test TF2Studio.slnx --no-build --disable-build-servers -m:1`: **176/176 pruebas superadas** (`0` fallidas, `0` omitidas).
- [x] **Ajustes finales DX9 en Viewmodels transparentes y limpieza de Hitsound / Killsound (`TransparentViewmodelService`, `Tf2CfgGeneratorService`, `Tf2AudioAssetService`, `ProjectExtrasViewModel`, `HudScreenService`):**
  - `CreateFlatNormalVtf4x4(opacity)` graba el canal Alfa real `(128, 128, 255, maskAlpha)` en `materials/vgui/replay/thumbnails/tf2studio_refract.vtf` (`maskAlpha = Round((1 - opacity) * 255)`, p. ej. `0.66 → 87`) y `BuildRefractVmt` emite el bloque canónico compatible con VGUI sin `$translucent`: `"%keywords" "tf"`, `"$refractamount" "0.0"`, `"$refracttint" "{255 255 255}"`, `"$refractblur" "0.0"`, `"$scale" "[1 1]"`, `"$normalmap" "vgui/replay/thumbnails/tf2studio_refract"`.
  - `UpsertOverlayBlock` inserta siempre `TF2StudioTransparentViewmodel` al final del bloque raíz `HudLayout` en `scripts/hudlayout.res` (`"alpha" "255"`), y `Tf2CfgGeneratorService.BuildBaseCfg` añade `mat_hdr_level "0"`, `mat_colcorrection_disableentities "1"` y `mat_colorcorrection "0"` junto a las CVars de motion blur y bloom cuando los viewmodels transparentes están activos.
  - Al pulsar **Quitar** (`ClearHitsound` / `ClearKillsound`) o guardar sin ruta personalizada, `Tf2AudioAssetService.DeleteProjectAudio` elimina `sound/ui/hitsound.wav` / `killsound.wav` (y carpetas vacías) del proyecto y `HudScreenService.InstallToCustomAsync` ejecuta `CleanOrphanedAudioFiles` para limpiar restos en `tf/custom/<hud>/sound/ui/`.
  - Pruebas actualizadas en `TF2Studio.Tests/Phase18ProjectExtrasTests.cs` (`0` advertencias, `0` errores, `176/176` superadas).

---

## Fase 21 — Multiselección, Relación de Aspecto y Módulo de Miras (`feat/pro-multiseleccion-y-miras`, Rama 3)

### Cambios realizados

- [x] **Selección múltiple, marquesina y alineación en bloque (`CanvasAlignmentCalculator`, `HudUndoActions`, `CanvasMarqueeBehavior`, `HitboxInteractionBehavior`, `HudWorkspaceViewModel`, `HudWorkspaceView.xaml`):**
  - Añadida selección múltiple con `Shift + Clic` y recuadro de arrastre (`CanvasMarqueeBehavior`) sobre el fondo del lienzo respetando los controles bloqueados o no visibles.
  - Movimiento conjunto de todos los elementos seleccionados (`BatchDragDeltaCommand` / `ApplyBatchDragDeltaCommand`) con deshacer/rehacer atómico mediante `BatchMoveElementsAction` y `BatchElementSnapshotChange`.
  - Barra contextual de alineación rápida en bloque (`AlignLeft`, `AlignCenterH`, `AlignRight`, `AlignTop`, `AlignCenterV`, `AlignBottom`) calculada con `CanvasAlignmentCalculator.ComputeAlignedPositions`.
- [x] **Selector de relación de aspecto (`VguiLayoutResolver`, `HudScreenParser`, `HudCanvasItemViewModel`, `HudWorkspaceViewModel`, `HudWorkspaceView.xaml`):**
  - Parametrización de `CanvasWidth` (`854` en `16:9`, `768` en `16:10`, `640` en `4:3`, manteniendo `CanvasHeight = 480`) mediante `HudAspectRatio` y `SetAspectRatio` en `VguiLayoutResolver`.
  - Selector `16:9` / `16:10` / `4:3` en la cabecera del lienzo que recalcula en vivo los elementos del lienzo (`ActiveCanvasWidth` / `ActiveCanvasHeight`), el recorte (`ClampBoundsToCanvas`) y las guías de encaje (`SnapGuideCalculator`).
- [x] **Módulo de Miras (Crosshair) dentro de Proyecto (`ProjectExtrasConfig`, `HudCrosshairService`, `Tf2CfgGeneratorService`, `ProjectExtrasViewModel`, `ProjectExtrasWindow.xaml`):**
  - Agregada la configuración `CrosshairSettings` en `ProjectExtrasConfig.cs` con opciones para **Mira del juego** (`crosshair`, `cl_crosshair_scale`, `cl_crosshair_file`, `cl_crosshair_red`/`green`/`blue`, `cl_crosshairalpha` en `Tf2CfgGeneratorService.BuildBaseCfg`) y **Mira centrada del HUD** (`TF2StudioCrosshair` con `CExLabel`, `xpos "cs-0.5"`, `ypos "cs-0.5"` y `proportionaltoparent "1"` gestionada en `scripts/hudlayout.res` mediante `HudCrosshairService` sin alterar `TF2StudioTransparentViewmodel` ni otros bloques).
  - Nueva pestaña **Miras** en `ProjectExtrasWindow.xaml` (y `ProjectExtrasViewModel`) redactada en lenguaje natural, con selector de símbolo, tamaño, fuente, color RGBA con muestras y selector nativo, además de vista previa/resumen actualizada en **Resumen CFG**.

### Verificación

- `TF2Studio.App/Views/HudWorkspaceView.xaml` y `ProjectExtrasWindow.xaml`: UTF-8 con BOM verificado (`BOM=True`) y recursos `{StaticResource ...}` validados contra `App.xaml` y `Controls.xaml`.
- `dotnet build TF2Studio.slnx --no-restore --disable-build-servers -m:1`: **Correcta** — **0 advertencias, 0 errores**.
- `dotnet test TF2Studio.slnx --no-build --disable-build-servers -m:1`: **180/180 pruebas superadas** (`0` fallidas, `0` omitidas), incluyendo los 4 tests nuevos de `TF2Studio.Tests/Phase21MultiSelectAspectAndCrosshairTests.cs`.

---

## Fase 22 — Fondos de Menú, Video de Inicio y Música (`feat/fondos-intro-y-musica`, Rama 4)

### Cambios realizados

- [x] **Modelos y decodificación de imágenes (`ProjectExtrasConfig`, `IImageDecodeService`, `WpfImageDecodeService`, `VtfGenerator`):**
  - Añadida `MenuMediaSettings` (`CustomBackgroundImagePath`, `OverrideSeasonalBackgrounds`, `SkipStartupVideo`, `CustomStartupVideoPath`, `CustomMenuMusicPath`) en `ProjectExtrasConfig.cs`.
  - Creado `IImageDecodeService` con `DecodedRgbaImage` en `TF2Studio.Application/Interfaces/` (sin dependencias circulares) y su implementación `WpfImageDecodeService` con `BitmapDecoder` + `FormatConvertedBitmap` para `.png`, `.jpg`, `.jpeg` y `.bmp`.
  - Ampliado `VtfGenerator.cs` para generar texturas de `1024×1024` y `2048×1024` (`ToPowerOfTwo` hasta `2048`).
- [x] **Fondos del menú principal y eventos de temporada (`MenuBackgroundService`, `Tf2TextureCacheService`, `HudWorkspaceViewModel`):**
  - Creado `MenuBackgroundService.cs` que genera los 6 pares estándar (`background01`, `background_2fort`, `background_upward`, `background_gravelpit`, `background_mvm`, `background_xmas2011`) en versiones normal y `*_widescreen.vtf` + `.vmt` dentro de `materials/console/`.
  - Actualiza de forma sin pérdida el bloque `"Background"` y las secciones `if_halloween_*` / `if_fullmoon` / `if_christmas_*` en `resource/ui/mainmenuoverride.res`, sincroniza el `HudScreenDocument` activo en memoria si **Menú principal** está abierto en el lienzo (evitando que un `Guardar` posterior pise los cambios) e invalida la caché de materiales (`Tf2TextureCacheService.InvalidateMaterialCache`). Incluye restauración completa al puente clásico de TF2.
- [x] **Video de inicio y música del menú (`StartupAndMusicService`, `WaveAudioPreviewService`, `HudScreenService`):**
  - Creado `StartupAndMusicService.cs` para escribir `media/startupvids.txt` vacío al saltar intro, copiar un `.bik` propio referenciado en `media/startupvids.txt`, o importar música `.mp3` / `.wav` (con autoconversión PCM 16-bit vía `Tf2AudioAssetService`) hacia `sound/ui/gamestartup1.*`.
  - Ampliado `IAudioPreviewService` y `WaveAudioPreviewService` con `PlayMediaFilePreview` basado en WPF `MediaPlayer` (`Stop()` + `Close()` al detener o cerrar `ProjectExtrasWindow`).
  - Ampliada la validación y limpieza de huérfanos (`media/`, `materials/console/`, `sound/ui/gamestartup1.*`) en `HudScreenService.cs` para `ExportHudAsync` e `InstallToCustomAsync`.
- [x] **UI en español natural (`ProjectExtrasWindow.xaml`, `ProjectExtrasViewModel.cs`, `WpfFilePickerService.cs`):**
  - Nueva pestaña **Fondos y Entrada** (índice `4`, desplazando **Resumen CFG** al `5`) con vista previa inmediata, check de eventos de temporada, restauración del fondo clásico, salto o selección de `.bik` y reproducción **▶ Escuchar** / restauración de música.

### Verificación

- `TF2Studio.App/Views/ProjectExtrasWindow.xaml`, `HudWorkspaceView.xaml` y `ElementDetailWindow.xaml`: UTF-8 con BOM verificado (`BOM=True`).
- `dotnet build TF2Studio.slnx --no-restore --disable-build-servers -m:1` y `dotnet test TF2Studio.slnx --no-build --disable-build-servers -m:1`: **0 advertencias, 0 errores**; **187/187 pruebas superadas** (`0` fallidas, `0` omitidas), incluyendo `Phase22BackgroundIntroAndMusicTests.cs`, `Phase17LockHideAndTopBarTests.cs` y `Phase19UxLayersAndGuidesTests.cs`.
- [x] **Ajustes post-prueba en TF2 (Música del menú, anclaje `TopBar`/`FindAGameButton` y menú `Ver`):**
  - Verificados `tf2_misc_dir.vpk` y `tf2_sound_misc_dir.vpk`: `scripts/game_sounds_ui.txt` no existe en el VPK (únicamente la entrada de mezcla `"MainMenuMusic" "ui/gamestartup"` en `scripts/soundmixers.txt`), y todas las pistas de inicio del juego son **`.mp3`** (`sound/ui/gamestartup1.mp3`..`gamestartup29.mp3` + `sound/ui/holiday/gamestartup_soldier.mp3`, `gamestartup_saxxy.mp3`, `gamestartup_halloween.mp3`, `gamestartup_halloween1.mp3`).
  - Creado `WindowsMediaFoundationMp3Converter` (Media Foundation nativo de Windows sin paquetes NuGet) e integrado en `StartupAndMusicService.ImportMenuMusicAsync` + `ProjectExtrasViewModel`: transcodifica automáticamente `.wav` o `.mp3` con frecuencia distinta de `44100 Hz` a **MP3 MPEG-1 Layer III a `44100 Hz`** y replica la pista en los **33 slots `.mp3`** exactos del VPK, limpiando huérfanos en `sound/ui/` y `sound/ui/holiday/`.
  - En `HudScreenParser.cs`:
    - `ClearAnchoringOnManualMove` limpia `pin_to_sibling`, `pin_to_sibling_corner` y `pin_corner_to_sibling`, y restablece únicamente `"pinCorner" "0"` y `"autoResize" "0"` al mover controles manualmente (incluidos los botones de `TopBar` como `FindAGameButton`, sin agregar `pin_to_sibling "Gradient"`, evitando coordenadas negativas en Source VGUI).
    - Añadido `"TopBar"` a `AutoExpandableParentContainerNames` (`ComputeTopBarEnclosingRect`, `FreezeTopBarProportionalChildrenHeights`, `SyncMatchmakingDashboardBounds`): al mover un hijo debajo de `y = 35`, `TopBar` y `MMDashboard` (`tall` y `expanded_height`) crecen para no recortarlo, fijan en píxeles las alturas relativas (`f5`, `f6`, `f0`, `p1`) de `BGPanel`, `Gradient`, `OuterShadow` y botones, fijan `"pinCorner" "0"` y `"autoResize" "0"` en `TopBar` y desactivan `"mouseinputenabled" "0"` en `TopBar` y `MMDashboard` para no bloquear clics debajo.
  - En `HudPreviewVisibilityPolicy`, `HudCanvasItemViewModel`, `HudWorkspaceViewModel` y `HudWorkspaceView.xaml`: separado el menú `Ver` en **Elementos ocultos de TF2** (`ShowHiddenElements`, borde ámbar) y **Ocultados por mí** (`ShowUserHiddenElements`, apagado por defecto, borde coral, siempre accesible desde **Capas**).
  - En `HudVisualElement.IsPositionLocked`, `HudScreenParser`, `HudCanvasItemViewModel`, `ElementDetailViewModel`, `HudWorkspaceViewModel`, `HudWorkspaceView.xaml` y `ElementDetailWindow.xaml`: marcados los controles dinámicos de `TopBar` (`FindAGameButton`, `ResumeButton`, `DisconnectButton`, `QueueContainer` y `PartySlot0`..`PartySlot5`) como no arrastrables/no redimensionables en el lienzo (`CanMoveOrResize == false`), manteniendo 100 % editables su color, fuente, texto, imagen y visibilidad tanto en el inspector como en **Editar en detalle...**, mientras `QuitButton`, `BGPanel` y `Gradient` permanecen libres.

---

## Fase 23 — Pantallas de Carga, Selector de Equipo, Chat y Botón de Acción TF2 (`feat/pantallas-carga-equipo-y-chat`, Rama 5)

### Cambios realizados

- [x] **Plantillas oficiales y ruta real en `Templates/DefaultTF2/` (`TF2Studio.App.csproj`):**
  - Verificados `resource/ui/statsummary.res` y `resource/ui/teammenu.res`, y extraídos desde VPK hacia `Templates/DefaultTF2/`:
    - `resource/loadingdialog.res` y `resource/loadingdialognobanner.res` desde `tf2_misc_dir.vpk` (rutas reales de Source/TF2, no `resource/ui/`).
    - `resource/ui/basechat.res` desde `hl2_misc_dir.vpk`.
  - Elevado el conjunto de plantilla base a `308` archivos y verificada la copia automática al directorio de salida de `TF2Studio.App` (`Templates/DefaultTF2/resource/loadingdialog.res`, `resource/loadingdialognobanner.res` y `resource/ui/basechat.res`).
- [x] **Catálogo, parser y localización (`HudScreenCatalog`, `HudScreenParser`, `HudScreenService`, `HudControlDisplayNames`, `Tf2LocalizationService`):**
  - Registradas en `HudScreenCatalog`: `loading_stats` (*Pantalla de carga y estadísticas*, `resource/ui/statsummary.res`), `loading_dialog` (*Barra de carga*, `resource/loadingdialog.res`) y `team_menu` (*Selector de equipo*, `resource/ui/teammenu.res`) bajo **Menú**, e `in_game_chat` (*Chat en partida*, `resource/ui/basechat.res`) bajo **En partida**.
  - Bloqueados como contenedores raíz de pantalla completa `TFStatsSummary` y `team` en `RootLockedContainerNames`.
  - Añadidos `LoadingDialog` (`380×220`) y `HudChat` (`280×120`) a `SiblingParentContainerNames` (preservando `ChatInputLine` en coordenadas globales `ypos 395`), junto con sincronización automática de `resource/loadingdialognobanner.res` en `HudScreenService.SaveScreenAsync` al guardar `loading_dialog` (para compatibilidad con servidores Casual/Valve sin banner).
  - Añadidos nombres amigables en español en `HudControlDisplayNames` y tokens de vista previa en `Tf2LocalizationService` (`%maplabel%` → `"2FORT"`, `%gametype%` → `"CAPTURA LA BANDERA"`, `%tip%`/`%tiptext%` → `"Consejo de clase..."`, `%chat%` → `"[Equipo] Medic: ¡Listo!"`).
- [x] **Botón de acción TF2 para Menú principal (`HudVisualElement`, `Tf2MenuActionCatalog`, `HudScreenParser`, `HudCanvasItemViewModel`, `HudWorkspaceViewModel`, `ElementDetailViewModel`, `HudWorkspaceView.xaml`, `ElementDetailWindow.xaml`):**
  - Añadido `HudElementKind.ActionButton` y `CommandRaw` en `HudVisualElement` / `HudElementSnapshot` para insertar un `CExButton` real movible y estilizable en `resource/ui/mainmenuoverride.res` (`Agregar elementos → Botón de acción TF2`, visible en **Menú principal**).
  - Creado `Tf2MenuActionCatalog` con las 7 acciones reales en español expuestas en un `ComboBox` del Inspector y **Editar en detalle...**: `Buscar partida / Jugar` (`OpenMatchmakingLobby`), `Inventario` (`OpenCharacterLoadoutDialog`), `Tienda` (`OpenGeneralStoreDialog`), `Servidores comunitarios` (`OpenServerBrowser`), `Opciones` (`OpenOptionsDialog`), `Desconectar` (`disconnect`) y `Salir del juego` (`quit`).

- [x] **Corrección final de comandos del Botón de acción TF2 (`Tf2MenuActionCatalog`, `HudScreenParser`, `HudWorkspaceViewModel`):**
  - Inspeccionados `resource/ui/mainmenuplaylistentry.res`, `resource/ui/matchmakingplaylist.res` y los binarios x64 reales (`tf/bin/x64/client.dll` y `bin/x64/GameUI.dll`):
    - `find_game` solo existe dentro de `CTFMatchmakingDashboard::OnCommand` (`matchmakingdashboard.res`).
    - `play_casual` y `play_competitive` solo existen dentro de `CTFPlaylistPanel::OnCommand` (`mainmenuplaylistentry.res` con `"actionsignallevel" "2"`), y `open_casual` solo dentro de `CCompAccessSlidePanel::OnCommand`; `toggle_play_menu` no existe en `client.dll`/`GameUI.dll`.
    - `CHudMainMenuOverride::OnCommand` (`mainmenuoverride.res`) no maneja ninguno de esos ni existe un `ConCommand` para abrir Casual/Competitivo desde `MainMenuOverride` (para eso TF2 usa `FindAGameButton` dentro de **Selector de modo / `matchmakingdashboard.res`**).
  - Actualizado `Tf2MenuActionCatalog` para incluir exclusivamente acciones reales verificadas en `mainmenuoverride.res` (`CHudMainMenuOverride::OnCommand`, `GameUI.dll` y `ConCommands` de `client.dll`): Inventario (`engine open_charinfo`), Tienda (`engine open_store`), Servidores comunitarios (`OpenServerBrowser`), Crear servidor local (`engine gamemenucommand OpenCreateMultiplayerGameDialog`), Contratos / Misiones (`questlog`), Opciones (`OpenOptionsDialog`), Opciones avanzadas (`engine opentf2options`), Desconectar (`engine disconnect`) y Salir del juego (`engine quit`).
  - `Tf2MenuActionCatalog.NormalizeCommand` migra automáticamente tanto los comandos antiguos inventados como `"find_game"` / `"OpenMatchmakingLobby"` hacia comandos funcionales en `mainmenuoverride.res` (`OpenServerBrowser`), y `AddActionButton` usa `InventoryCommand` como acción inicial.

### Verificación

- `TF2Studio.App/Views/HudWorkspaceView.xaml` y `ElementDetailWindow.xaml`: UTF-8 con BOM verificado (`BOM=True`).
- Copia al directorio de salida (`TF2Studio.App\bin\Debug\net10.0-windows\Templates\DefaultTF2\`): `loadingdialog.res`, `loadingdialognobanner.res` y `basechat.res` verificados (`OutExists=True`).
- `dotnet build TF2Studio.App\TF2Studio.App.csproj --no-restore --disable-build-servers -m:1 "-p:OutDir=<temporal>"` (usado para sortear el bloqueo `MSB3021` sobre `TF2Studio.App\bin\Debug\net10.0-windows\TF2Studio.HUD.dll` mientras `TF2Studio.App.exe` estaba en ejecución): **0 advertencias, 0 errores**.
- `dotnet test TF2Studio.Tests\TF2Studio.Tests.csproj --no-restore --disable-build-servers -m:1`: **193/193 pruebas superadas** (`0` con error, `0` omitidas), incluyendo `Phase23LoadingTeamAndChatTests.cs` y la actualización a `308` archivos de plantilla en `HudEditorServicesTests.cs`.

---

## Mejora de Selector de modo (`TopBar` + `FindAGameButton` + `QuitButton` sincronizados)

### Cambios realizados

- [x] **Desbloqueo y sincronización automática en par (`MatchmakingTopBarSync`, `HudScreenParser`, `HudCanvasItemViewModel`, `HudWorkspaceViewModel`, `ElementDetailViewModel`):**
  - Verificado en `jullxhud` (`resource/ui/matchmakingdashboard.res` y `resource/ui/mainmenuoverride.res`) que TF2 coloca el botón **Jugar / Buscar partida (`FindAGameButton`)** horizontalmente relativo a `QuitButton` (`QuitButton.X - FindAGameButton.Wide`) y verticalmente fijo en `ypos = "0"` dentro de `TopBar` dentro de `MMDashboard`.
  - Desbloqueado `FindAGameButton` de `PositionLockedTopBarChildNames` (`ResumeButton`, `DisconnectButton`, `QueueContainer` y `PartySlot0`..`PartySlot5` permanecen con `IsPositionLocked = true`), y mantenidos libres `TopBar` y `QuitButton`.
  - Implementado movimiento sincronizado en par automático (`MatchmakingTopBarSync.ApplyFindAGamePairBounds` y vista previa en vivo en `HudWorkspaceViewModel`): al arrastrar o editar `FindAGameButton` en `(X, Y)`, mueve `TopBar` en `Y`, aplica el esquema compacto (`MMDashboard` con `ypos = Y`, `tall`/`expanded_height = 35`, `zpos "2"` por encima de `MainMenuOverride`, `resize_time "0"` y `TopBar` en `ypos "0"`, `"pinCorner" "0"`, `"autoResize" "0"`, manteniendo `"mouseinputenabled" "1"` en ambos para recibir clics en `FindAGameButton` sin cubrir los botones de `mainmenuoverride.res`), deja `FindAGameButton` visible en `ypos = "0"` local, mueve `QuitButton` en `X` a `X + FindAGameButton.Width`, y actualiza en vivo a `ResumeButton` (`Undo`/`Redo` atómico mediante `BatchMoveElementsAction`).
  - Al recargar un `matchmakingdashboard.res` con `MMDashboard` movido en `ypos` (estilo `jullxhud`), `HudScreenParser` hereda automáticamente ese offset vertical hacia `TopBar` y sus controles.
  - Al mover `TopBar` o `QuitButton` directamente (incluyendo si `QuitButton` está oculto por el usuario, conservando su `xpos` en lugar de escribir `"9999"`), `FindAGameButton` y `ResumeButton` reflejan su nueva posición en vivo en el lienzo y al recargar.
  - Excluido `TopBar` de `ElementDetailViewModel.IsActionButton` para no alterar el `"Command" "find_game"` nativo de `FindAGameButton`.
- [x] **Avisos claros en español natural (`HudWorkspaceView.xaml`, `ElementDetailWindow.xaml`, `MatchmakingTopBarSync`):**
  - En controles bloqueados de `TopBar` (`ResumeButton`, `DisconnectButton`, `QueueContainer`, `PartySlot0`..`PartySlot5`), explica en lenguaje natural sin jerga técnica que para mover *Buscar partida / Jugar* arriba o abajo se mueve *Barra superior (`TopBar`)*, y para moverlo a izquierda o derecha se mueve *Salir (`QuitButton`)*.
  - En `FindAGameButton`, `QuitButton` y `TopBar`, muestra un aviso natural indicando que *Buscar partida* y *Salir* se mueven sincronizados (y *Barra superior* acompaña en vertical) para que TF2 respete la posición en todo momento.

### Verificación

- `TF2Studio.App/Views/HudWorkspaceView.xaml` y `ElementDetailWindow.xaml`: UTF-8 con BOM verificado (`BOM=True`).
- `dotnet build TF2Studio.slnx --no-restore --disable-build-servers -m:1`: **0 advertencias, 0 errores**.
- `dotnet test TF2Studio.slnx --no-build --disable-build-servers -m:1`: **195/195 pruebas superadas** (`0` con error, `0` omitidas), incluyendo las nuevas pruebas en `Phase17LockHideAndTopBarTests.cs`.

---

## Fase 24 — Menús de Clase y Objetivos de Mapa (`feat/menus-clase-y-objetivos`, Rama 6)

### Cambios realizados

- [x] **Plantillas reales verificadas en `Templates/DefaultTF2/` y `tf2_misc_dir.vpk`:**
  - Confirmada la presencia de `resource/ui/build_menu/hudmenuengybuild.res`, `resource/ui/destroy_menu/hudmenuengydestroy.res`, `resource/ui/disguise_menu/hudmenuspydisguise.res`, `resource/ui/hudobjectivekothtimepanel.res` y `resource/ui/objectivestatusescort.res` (el VPK no contiene `hudescort.res`; el archivo oficial de Payload es `objectivestatusescort.res` con el contenedor hermano `ObjectiveStatusEscort`).
- [x] **Catálogo y contenedores sincronizados (`HudScreenCatalog`, `HudScreenParser`, `HudVisualElement`, `HudCanvasItemViewModel`):**
  - Registradas en `HudScreenCatalog` bajo **En partida**: `engy_build` (*Construir (Engineer)*), `engy_destroy` (*Destruir (Engineer)*), `spy_disguise` (*Disfraz (Spy)*), `koth_timer` (*Cronómetro KOTH*) y `payload_cart` (*Carreta (Payload)*).
  - Mapeados en `HudLayoutContainersByFileName` y `DefaultContainerBounds`: `hudmenuengybuild.res` → `HudMenuEngyBuild`, `hudmenuengydestroy.res` → `HudMenuEngyDestroy`, `hudmenuspydisguise.res` → `HudMenuSpyDisguise` y `hudobjectivekothtimepanel.res` → `HudKothTimeStatus` (guardados mediante `SaveMergedHudLayoutBlockAsync` preservando `HudWeaponAmmo`, `HudDeathNotice` y `TF2StudioCrosshair`).
  - Añadido `ObjectiveStatusEscort` (`400×150` en `c-200, r150`) a `SiblingParentContainerNames`, `AutoExpandableParentContainerNames` y `DefaultContainerBounds`.
  - Filtrados en `IsVisualElementBlock` todos los subbloques condicionales `if_*` (`if_multiple_trains*`, `if_single_with_hills*`, `if_team_*`) para conservarlos intactos en VDF sin exponerlos como elementos visuales sueltos.
  - Subelementos internos de tarjetas de Engineer y Spy (`active_item_*`, `already_built_item_*`, `cant_afford_item_*`, `inactive_item_*`, `unavailable_item_*`, `class_item_red_1..9`, `class_item_blue_1..9`): resueltos desde sus archivos hermanos y `#base` (`sentry_active.res` → `base_active.res`, `scout_red.res`, etc.) vía `HudVisualElement.PreviewTemplateBlock` para vista previa fiel (con `"icon"` / `"iconColor"`) sin inyectar bloques falsos en el `.res` al guardar.
  - Soporte `useMinmode` en `PopulateSubElements` / `CollectSubElementsRecursive` y `HudCanvasItemViewModel.RecalculateSubElementsForSize` (`TimePanelValue` de `BlueTimer` / `RedTimer` en `hudobjectivekothtimepanel.res` usa `xpos_minmode`, `ypos_minmode`, `wide_minmode` y `font_minmode` al activar modo compacto), y protección en `ComputeEnclosingContainerRect` para no deformar desplazamientos negativos nativos de `*_minmode` (`-14` en `BlueTimer`/`RedTimer`) al mover `HudKothTimeStatus`.
- [x] **Nombres amigables y tokens de vista previa (`HudControlDisplayNames`, `Tf2LocalizationService`):**
  - Añadidos nombres en español para los menús de Engineer/Spy, tarjetas `1..4` / `1..9`, controles KOTH (`HudKothTimeStatus`, `BlueTimer`, `RedTimer`, `ActiveTimerBG`) y Payload (`ObjectiveStatusEscort`, `LevelBar`, `ProgressBar`, `HomeCPIcon`, `SimpleControlPointTemplate`, `EscortItemPanel`).
  - Añadido `"recede" = "12"` en `Tf2LocalizationService.PreviewRuntimeVariables` para `%recede%`.

### Verificación

- `dotnet build TF2Studio.slnx --no-restore --disable-build-servers -m:1`: **0 advertencias, 0 errores**.
- `dotnet test TF2Studio.slnx --no-build --disable-build-servers -m:1`: **199/199 pruebas superadas** (`0` con error, `0` omitidas), incluyendo `Phase24ClassMenusAndObjectivesTests.cs`.

---

## Rediseño visual "Papel flotante" (`feat/ui-papel-flotante`)

### Cambios realizados

- [x] **Paleta estricta Blanco y Negro, fondo punteado y diccionario de estilos (`Themes/LightTheme.xaml`, `Themes/DarkTheme.xaml`, `Themes/Controls.xaml`, `Services/ThemeService.cs`):**
  - Tema Claro estricto Blanco y Negro (`#FAFAFA` fondo, `#D4D4D8` puntos, `#FFFFFF` tarjetas flotantes, `#FAFAFA` subtarjetas, `#F4F4F5` inputs, `#E4E4E7` hover y bordes, `#09090B` / `#52525B` textos, acento primario `#18181B` con texto `#FFFFFF`) y Tema Oscuro equivalente (`#09090B` fondo, `#27272A` puntos, `#121215` tarjetas, `#1C1C21` inputs, `#27272A` hover y bordes, `#FAFAFA` / `#A1A1AA` textos, acento primario `#FAFAFA` con texto `#09090B`), eliminando tonos crema y acentos azules en botones, badges, selecciones y pestañas.
  - Definido `WorkspaceDottedBackgroundBrush` (`DrawingBrush`) en ambos temas y corregido `ThemeService.SwapCustomThemeDictionary` para insertar siempre `LightTheme.xaml`/`DarkTheme.xaml` después de los diccionarios internos de WPF-UI y antes de `Controls.xaml` al alternar tema en vivo.
  - Añadidos estilos reutilizables en `Controls.xaml` (`FloatingCardShadow`, `FloatingDockShadow`, `FloatingCardBorderStyle`, `FloatingDockBorderStyle`, `PaperInputTextBoxStyle`, `PaperComboBoxStyle`, `UnderlineTabControlStyle`, `UnderlineTabItemStyle`, `PillTabControlStyle`, `PillTabItemStyle`, `PaperListBoxItemStyle`, `PillToolButtonStyle`, `ContrastActionButtonStyle`, `DangerOutlineButtonStyle`, `ThemePillButtonStyle`).
- [x] **Vista 1 — Inicio, Ventana principal y Nuevo Proyecto (`HomeView.xaml`, `MainWindow.xaml`, `MainViewModel.cs`, `CreateProjectWindow.xaml`):**
  - Fondo punteado neutro, tarjeta flotante izquierda con buscador `#F4F4F5` y subtarjetas `#FAFAFA` / `#18181C`, badge `T2` monocromo y tarjetas de acción limpias a la derecha; ocultada la píldora duplicada de tema de `MainWindow.xaml` cuando el editor de HUD está abierto (`IsNotHudWorkspace`).
- [x] **Vista 2 — Editor de HUD (`HudWorkspaceView.xaml`, `HudWorkspaceViewModel.cs`):**
  - Cabecera única superior (`52 px`) con badge `T2`, nombre del proyecto, píldora `HUD` y menú (`Archivo`, `Ver`, `Herramientas`, `Proyecto`) a la izquierda; píldora de tema en vivo, `Deshacer`, `Rehacer`, `• Instalar en TF2` y `Guardar` a la derecha.
  - Panel izquierdo flotante limpio a altura completa (`CornerRadius="16"` + sombra suave) con pestañas de subrayado (`Elementos` / `Capas`), sin la sección `AGREGAR ELEMENTOS` ni barra horizontal en el `TreeView` (`ScrollViewer.HorizontalScrollBarVisibility="Disabled"` y `TextTrimming="CharacterEllipsis"` en los nombres de pantalla).
  - Lienzo central sobre fondo punteado con un único dock flotante inferior de íconos (eliminada la barra inferior de `Ajustes globales` conservando sus propiedades en el ViewModel): `Seleccionar` | `Texto` | `Cuadrado` | `Círculo` | `PNG` | `GIF` | `Botón de acción TF2` (en Menú principal) | `- 100% +` | `16:9 (854×480)` con `ToolTip` al pasar el cursor, además de selección en `#FFFFFF` dentro del viewport oscuro.
  - Panel derecho flotante con `ScrollViewer` amplio para escalas DPI `125%` / `150%`, cabecera `ELEMENTO SELECCIONADO`, campos `PaperInputTextBoxStyle`, swatches integrados, `<ui:ToggleSwitch>` para **Visible en el HUD**, botones limpios `Editar en detalle...` y `Eliminar elemento` (`DangerOutlineButtonStyle`).
- [x] **Vista 3 — Modelos y coherencia en modales (`ModelSelectorView.xaml`, `ModelWorkspaceView.xaml`, `ElementDetailWindow.xaml`, `ExportHudWindow.xaml`, `ColorPickerWindow.xaml`, `RenameProjectWindow.xaml`, `ClientSchemeEditorWindow.xaml`, `ProjectExtrasWindow.xaml`):**
  - Aplicados fondo punteado, cabecera `52 px` con badge `T2` y píldora `MODELO 3D`, tarjetas flotantes y `<ui:ToggleSwitch>` para visibilidad en `ElementDetailWindow.xaml`, manteniendo MVVM estricto y cero paquetes NuGet nuevos.
  - Aplicado `PaperListBoxItemStyle` en `ClientSchemeEditorWindow.xaml` (`Colores` y `Fuentes`) con selección suave (`SurfaceHoverBrush`) y borde de acento (`AccentBrush`) para conservar el texto legible en Tema Claro y Oscuro, además de `PillTabControlStyle` / `PillTabItemStyle` (píldora invertida en Blanco y Negro: `#18181B`/`#FFFFFF` en claro y `#FAFAFA`/`#09090B` en oscuro) en `ClientSchemeEditorWindow.xaml` y `ProjectExtrasWindow.xaml`.

### Verificación

- Todos los 17 archivos `.xaml` de `TF2Studio.App` verificados con UTF-8 BOM (`BOM=True`) y auditados para `{StaticResource}` y `{DynamicResource}` en `LightTheme.xaml` / `DarkTheme.xaml`.
- `dotnet build TF2Studio.slnx --no-restore --disable-build-servers -m:1`: **0 advertencias, 0 errores**.
- `dotnet test TF2Studio.slnx --no-build --disable-build-servers -m:1`: **199/199 pruebas superadas** (`0` con error, `0` omitidas).

---

## Fase 25 — Inspector Inteligente, Botones Personalizables y Edición de Hijos (`feat/inspector-inteligente-y-botones`, Fase 1)

### Cambios realizados

- [x] **Clasificación real de controles por `ControlName` (`HudControlCapabilities.cs`, `HudVisualElement.cs`, `HudControlCapabilityResolver`):**
  - Definida taxonomía explícita (`CompositeContainer`, `TextButton`, `ImageButton`, `Label`, `Image`, `ProgressBar`, `Other`) con banderas booleanas de capacidad (`SupportsText`, `SupportsFont`, `SupportsImage`, `SupportsButtonStates`, `SupportsButtonImageColors`, `SupportsSubImage`, `SupportsBackgroundColor`, `SupportsForegroundColor`, `SupportsBorder`, `SupportsPaintBackgroundType`, `HasChildElements`) expuestas en `HudWorkspaceViewModel` y `ElementDetailViewModel` para ocultar campos sin efecto real (ej. `Texto` y `Tipo de fuente` en `EditablePanel` o `ImagePanel`).
- [x] **Botones personalizables por estado y resolución de esquema (`HudScreenParser.cs`, `ClientSchemeService.cs`, `HudCanvasItemViewModel.cs`, `ElementDetailViewModel.cs`, `HudWorkspaceViewModel.cs`):**
  - Lectura, vista previa en lienzo y escritura *lossless* de `defaultBgColor_override`, `armedBgColor_override`, `depressedBgColor_override`, `defaultFgColor_override`, `armedFgColor_override`, `depressedFgColor_override`, `image_drawcolor`, `image_armedcolor`, `border_default`, `border_armed` y `PaintBackgroundType`, activando automáticamente `paintbackground "1"` cuando el usuario asigna un fondo visible a un botón.
  - Soporte de nombres simbólicos de `ClientScheme.res` (`TanLight`, `Orange`, `Blank`) en selectores de color y vista previa en vivo, junto con conmutador de vista previa **Normal / Hover / Clic** (`HudButtonPreviewState`) en `ElementDetailWindow.xaml` (incluido tinte en vivo de `SubImage`).
- [x] **Navegación y edición directa de hijos en paneles compuestos (`HudScreenParser.cs`, `HudScreenService.cs`, `HudWorkspaceViewModel.cs`, `HudWorkspaceView.xaml`, `ElementDetailWindow.xaml`):**
  - Construcción recursiva de jerarquía editable (`NestedChildren` + enlaces `ParentContainerElement`) y guardado *lossless* dentro de su bloque padre en el `.res`.
  - Sección **"Elementos internos (hijos)"** tanto en el inspector derecho como en `ElementDetailWindow`, expansión en línea de hijos desde la pestaña **Capas**, miga de pan (`Padre › Hijo`) con botón **← Volver al contenedor**, y materialización segura sin duplicar claves para bloques `#base` (**Copiar bloque a este .res**) y `SubImage` (**Crear / personalizar SubImage**).
- [x] **Corrección de botones transparentes dentro de TF2 (`HudScreenParser.cs`, `HudVisualElement.cs`, `HudCanvasItemViewModel.cs`, `HudWorkspaceViewModel.cs`, `ElementDetailViewModel.cs`):**
  - Normalización automática de colores VDF (`NormalizeVdfColorValue`): todo color numérico de 3 componentes (`"R G B"`) o hexadecimal (`#RRGGBB` / `#AARRGGBB`) escrito en `.res` (`defaultBgColor_override`, `armedBgColor_override`, `depressedBgColor_override`, `defaultFgColor_override`, `armedFgColor_override`, `depressedFgColor_override`, `bgcolor_override`, `bgcolor`, `fgcolor_override`, `fgcolor`, `fillcolor`, `image_drawcolor`, `image_armedcolor`, `drawColor`, daño y killfeed) se escribe siempre con **4 componentes RGBA** (conservando intactos los nombres simbólicos de `ClientScheme.res` como `TanLight`, `Orange` o `Blank`).
  - Seguridad del canal `alpha`: añadido `OpacityModifiedByUser` en modelo, snapshot y ViewModels para garantizar que no se emita `"alpha" "0"` en controles visibles salvo que la opacidad configurada sea realmente `0 %`, restaurando `alpha "255"` al volver a hacer visible un elemento ocultado previamente sin `tf2studio_restore_bounds`.
  - Materialización segura de hijos (`MaterializeChildSubBlock` y `SyncElementToVdf`): nunca se persiste un `SubImage` vacío sin propiedad `"image"` ni un `SubButton` / botón anidado sin `"wide"`, `"tall"`, `"visible" "1"`, `"enabled" "1"`, `"paintbackground"` y `"paintborder"`.
  - Visibilidad real de fondo y borde en `CExButton` / `CExImageButton` (`Notifications_ShowButtonPanel_SB`, etc.): al aplicar un `defaultBgColor_override` o `bgcolor_override` visible se fuerza `"paintbackground" "1"`, se garantiza `"PaintBackgroundType"` válido (`"0"` por defecto si falta) y, si el usuario no eligió borde explícitamente (`!BorderModifiedByUser`), se reemplazan bordes opacos/texturizados de stock (`MainMenuButtonDefault`, `MainMenuButtonArmed`, `MainMenuButtonDisabled`, `MainMenuSubButtonBorder`, `QuickplayBorder`) por `"NoBorder"` (`"paintborder" "0"`).
- [x] **Overlay superior de selección real, contexto padre y resaltado Hover en vivo (`HudOverlayGeometry.cs`, `HoverCommandBehavior.cs`, `HudWorkspaceViewModel.cs`, `HudWorkspaceView.xaml`, `ElementDetailViewModel.cs`, `ElementDetailWindow.xaml`):**
  - Calculada la posición absoluta acumulada (`HudOverlayGeometry.ResolveAbsoluteBounds`) para elementos raíz e hijos anidados en `NestedChildren` (como `ClassBarLabel9A` en `statsummary.res`), respetando desplazamientos en vivo de contenedores padre.
  - Renderizado overlay superior (`Panel.ZIndex="9997"`, `IsHitTestVisible="False"`) siempre por encima del lienzo con marco de alto contraste Blanco/Negro, 4 esquinas marcadas, etiqueta flotante compacta con el nombre del elemento seleccionado y contorno punteado discreto del contenedor padre al seleccionar un hijo.
  - Añadido `HoveredElement` (`HudWorkspaceViewModel`) y `HoveredChildElement` (`ElementDetailViewModel`) conectados mediante `HoverCommandBehavior` a las listas de **Capas** y **Elementos internos (hijos)** para previsualizar en tiempo real un rectángulo punteado con su nombre al pasar el cursor.
- [x] **Limpieza visual de `ElementDetailWindow.xaml`:**
  - Eliminado el contorno azul heredado en el lienzo aislado, alineado con tarjetas `FloatingCardBorderStyle`, inputs `PaperInputTextBoxStyle`, combos `PaperComboBoxStyle` y lista de capas `PaperListBoxItemStyle` en Blanco y Negro.

### Verificación

- `HudWorkspaceView.xaml` y `ElementDetailWindow.xaml` verificados con UTF-8 BOM (`BOM=True`) y auditados sin claves `{StaticResource}` / `{DynamicResource}` faltantes.
- Nuevas pruebas unitarias en `TF2Studio.Tests/Phase25SmartInspectorAndButtonsTests.cs` (clasificación por `ControlName`, lectura/escritura *lossless* por estado + `ClientScheme`, edición de hijos en paneles compuestos, materialización sin duplicación, normalización a RGBA de 4 componentes, prevención de `SubImage` vacío / `alpha "0"` accidental, limpieza de `MainMenuButtonDefault` a `NoBorder` al editar fondo de botón, y resolución acumulada + hover/parent outline en `statsummary.res` / `HudOverlayGeometry`).
- `dotnet build TF2Studio.slnx --no-restore --disable-build-servers -m:1`: **0 advertencias, 0 errores**.
- `dotnet test TF2Studio.slnx --no-build --disable-build-servers -m:1`: **208/208 pruebas superadas** (`0` con error, `0` omitidas).

---

## Fase 26 — Anclajes Multi-resolución y UX del Lienzo (`feat/anclajes-multiresolucion-y-ux`, Fase 2)

### Cambios realizados

- [x] **Anclajes relativos multi-resolución `16:9`, `16:10`, `4:3` (`HudAnchorCalculator.cs`, `VguiLayoutResolver.cs`, `HudVisualElement.cs`, `HudScreenParser.cs`, `HudCanvasItemViewModel.cs`, `HudWorkspaceViewModel.cs`, `HudWorkspaceView.xaml`):**
  - Añadido selector explícito de anclaje horizontal (**Izquierda**, **Centro (`c-`)**, **Derecha (`r`)**) y vertical (**Arriba**, **Centro (`c-`)**, **Abajo (`r`)**), edición numérica sincronizada de `Offset X` / `Offset Y` junto con la expresión VDF real resultante (`c-120`, `r85`), casillas **Ancho `f0`** / **Alto `f0`** y configuración explícita de `pin_to_sibling` / esquinas (`PinToSiblingModifiedByUser`, opción `(Ninguno)`, botón **Quitar** `ClearPinToSiblingCommand`, preservación de geometría visual al desvincular vía `DetachPinToSiblingPreservingBounds` evitando expansión a `480`/`f0`, eliminación persistente en `.res` y ajuste de anchos/wrap en el inspector) con soporte completo de `Ctrl+Z` / `Ctrl+Y`.
  - Conservación inteligente de prefijos `c-` y `r` al arrastrar o ajustar con flechas en el lienzo, recalculando automáticamente respecto al ancho activo (`854`, `768` o `640`), más opción **Ver → Anclaje automático por zona** (`AutoAnchorByZoneEnabled`) para auto-asignar `c-` en el tercio central o `r` cerca del borde derecho/inferior en elementos sin anclaje previo.
  - Al cambiar entre `16:9`, `16:10` y `4:3`, se recalculan todas las posiciones (incluidos `NestedChildren` y overlays `HudOverlayGeometry`) y se muestran indicadores discretos en **Capas** (`· fuera 4:3` / `· recortado 4:3`) y en el inspector cuando un control visible queda fuera del área visible.
- [x] **Atajos de teclado MVVM en el lienzo (`CanvasKeyboardShortcutsBehavior.cs`, `HudScreenParser.cs`, `HudScreenService.cs`, `HudWorkspaceViewModel.cs`, `HudWorkspaceView.xaml`):**
  - `Ctrl+C`, `Ctrl+V` y `Ctrl+D` para copiar, pegar y duplicar elementos seguros (`CanDuplicateElement` + `CloneElementForDuplicate` con limpieza de `OriginalHeaderContent` y desplazamiento `+10 px`) registrados en `Undo/Redo`.
  - Flechas (`1 px`) y `Shift+Flecha` (`10 px`) para ajuste fino conservando anclajes relativos, junto con `Supr` (`Delete`) sin interferir cuando el foco está dentro de cajas de texto o combos editables.
- [x] **Ajustes globales en modal Blanco y Negro + búsqueda rápida en árbol (`GlobalSettingsWindow.xaml`, `GlobalSettingsWindow.xaml.cs`, `WpfDialogService.cs`, `IDialogService.cs`, `HudWorkspaceViewModel.cs`, `HudWorkspaceView.xaml`):**
  - Reexpuesto **Herramientas → Ajustes globales del HUD...** abriendo `GlobalSettingsWindow` en tema Blanco y Negro con acceso directo a fuente global y color global de `resource/clientscheme.res`.
  - Añadido buscador compacto en tiempo real en la pestaña **Elementos** (`TreeSearchText`) que filtra por nombre visible, identificador o ruta `.res`.

### Verificación

- `HudWorkspaceView.xaml` y `GlobalSettingsWindow.xaml` verificados con UTF-8 con BOM (`BOM=True`).
- Nuevas pruebas unitarias en `TF2Studio.Tests/Phase26MultiResAnchorsAndUxTests.cs` (cálculo/conversión/conservación de anclajes `c-`/`r`/`f0`, anclaje automático por zona, detección de desborde entre `16:9` y `4:3`, `pin_to_sibling` explícito, limpieza persistente de `pin_to_sibling` / `pin_corner`, preservación de tamaño compacto `210×25` en `ClassLabel` de `backpackpanel.res` al desvincular sin expandir a `480`, y duplicación `+10 px` con serialización de nueva clave).
- `dotnet build TF2Studio.slnx --no-restore --disable-build-servers -m:1`: **0 advertencias, 0 errores**.
- `dotnet test TF2Studio.slnx --no-build --disable-build-servers -m:1`: **214/214 pruebas superadas** (`0` con error, `0` omitidas).

---

## Fase 27 — Importación Robusta de HUDs de Terceros (`feat/qa-tf2-e-importacion-huds`, Fase 3)

### Cambios realizados

- [x] **Resolución recursiva, precedencia real y preservación de herencia `#base` (`VdfParser.cs`, `HudVisualElement.cs`, `HudScreenDocument.cs`, `HudScreenParser.cs`):**
  - Añadido soporte de BOM UTF-8 (`\uFEFF`) en trivia de `VdfParser` y propiedades `BaseMergedBlock`, `HudRootDirectory` y `Warnings` en los modelos de documento.
  - Ampliado `HudScreenParser.CollectBaseBlocks` con resolución recursiva hasta `MaxBaseDepth = 32`, rutas relativas con `../` y subcarpetas personalizadas (`custom_overrides/`, `../../resource/ui/custom/...`), respaldo automático desde `HudRootDirectory` y `Templates/DefaultTF2/`, exclusión segura de directivas/bloques de plataformas ajenas (`[$OSX]`, `[$LINUX]`, `[$X360]`) en lectura manteniendo la directiva intacta al guardar.
  - Añadida detección explícita de ciclos `#base` (`A → B → A`) mediante pila activa por ruta canónica (evitando bucles infinitos sin falsos positivos en grafos en diamante) con avisos no bloqueantes y soporte de precedencia real (`archivo hijo > último #base > primer #base`) mediante fusión recursiva de propiedades y subbloques (`MergeVdfBlockForPreview`).
  - Protegido el guardado *lossless* en `SyncElementToVdf` y `HudScreenService.SaveScreenAsync` (`ShouldWriteOverrideProperty` y omisión de elementos heredados sin cambios del usuario) para no aplanar herencia ni copiar propiedades de `#base` dentro de archivos hijos que solo definen overrides parciales.
- [x] **Tolerancia a HUDs comunitarios, `info.vdf` y animaciones (`LoadProjectUseCase.cs`, `HudImportDiagnostics.cs`, `HudScreenService.cs`, `HudWorkspaceViewModel.cs`, `HudWorkspaceView.xaml`):**
  - `LoadProjectUseCase` tolera carpetas con `info.vdf` comunitario (comentarios, claves extra, `ui_version "2"` / `"3"` o faltante), apertura directa de `info.vdf` usando su carpeta contenedora como raíz, `customizations/`, `scripts/hudlayout.res`, `resource/clientscheme.res` y envoltorios simples de archivos comprimidos (`budhud-main/budhud/`).
  - Añadido selector nativo de carpetas (`IDialogService.SelectFolder` con `Microsoft.Win32.OpenFolderDialog` en `WpfDialogService`) junto a acciones separadas **Abrir proyecto** (`.tf2studio.json` / `info.vdf`) e **Importar carpeta de HUD...** (`ImportHudFolderCommand`) en `HomeView.xaml`, `HomeViewModel.cs`, `HudWorkspaceView.xaml` (menú `Archivo`) y `HudWorkspaceViewModel.cs`.
  - Resolución equivalente en `HudScreenService` (`ResolveScreenCandidate` / `ResolveScreenFilePath`) para pantallas ubicadas en variantes (`store/v1/storepanel.res`, `resource/ui/custom/...`, `customizations/...`, `loadingdialognobanner.res`, o archivos con `#base` equivalente) sin lanzar excepciones.
  - Nuevo inspector `HudImportDiagnostics` para reportar de forma no bloqueante animaciones personalizadas (`scripts/hudanimations_*.txt`, `hudanimations_manifest.txt`), subcarpetas comunitarias, `#base` en `clientscheme.res`, directivas no estándar y avisos de pantalla dentro de un banner colapsable en Blanco y Negro en `HudWorkspaceView.xaml` y en `StatusMessage`.
- [x] **Previsualización real de contenedores ocultos/desplazados y menú principal estilo `jullxhud` (`HudVisualElement.cs`, `HudScreenParser.cs`, `HudCanvasItemViewModel.cs`, `HudWorkspaceViewModel.cs`, `HudWorkspaceView.xaml`):**
  - Contenedores en `scripts/hudlayout.res` o hermanos desplazados fuera de pantalla (`9999` / `99999`) o con `wide "0"` / `tall "0"` / `visible "0"` (`HudMenuSpyDisguise`, `HudMenuEngyBuild`, `HudMenuEngyDestroy`): se previsualizan centrados en `DefaultContainerBounds` (también al alternar `minmode` y proporciones) para renderizar todos sus hijos en el lienzo manteniendo `99999`/`0` intactos en disco al guardar si el usuario no mueve el contenedor.
  - Previsualización en solo lectura de botones de `resource/gamemenu.res` estilizados con `MainMenuOverride.Button_KV` (`button_x_offset`, `button_y`, `button_y_delta`) y respaldo visual de consola (`materials/console/background*.vtf` via `MainMenuBackdropImageSource`) cuando `mainmenuoverride.res` omite `Background`, sin materializar bloques artificiales al guardar.
  - Badges discretos en **Capas** (`· fuera de pantalla`, `· tamaño 0`, `· fuera de pantalla · tamaño 0`) para controles movidos a `9999` o tamaño `0`.

### Verificación

- `HomeView.xaml` y `HudWorkspaceView.xaml` verificados con UTF-8 con BOM (`BOM=True`).
- Nuevas pruebas unitarias en `TF2Studio.Tests/Phase27ThirdPartyHudImportTests.cs` con fixtures estilo **ToonHUD**, **budhud** y **jullxhud** (`#base` multinivel con `../` y subcarpetas personalizadas, detección de ciclos `#base`, precedencia `hijo > último #base > primer #base` + guardado *lossless* sin aplanar herencia, apertura directa desde `info.vdf`, importación tolerante con `info.vdf` comunitario, `customizations/`, `scripts/hudanimations_budhud.txt` y variantes, previsualización centrada de `HudMenuSpyDisguise` en `99999`/`0×0` preservando `hudlayout.res`, y síntesis `GameMenu.res` + `Button_KV` + badges `9999`/`0` en `mainmenuoverride.res`).
- `dotnet build TF2Studio.slnx --no-restore --disable-build-servers -m:1`: **0 advertencias, 0 errores**.
- `dotnet test TF2Studio.slnx --no-build --disable-build-servers -m:1`: **221/221 pruebas superadas** (`0` con error, `0` omitidas).

---

## Fase 28 — Expansión y Cierre de Alcance (`feat/expansion-y-cierre-alcance`, Fase 4)

### Cambios realizados

- [x] **Nuevas pantallas HUD reales en `HudScreenCatalog` bajo *En partida* (`HudScreenCatalog.cs`, `HudControlDisplayNames.cs`, `Tf2LocalizationService.cs`, `HudScreenParser.cs`):**
  - Verificadas las plantillas oficiales en `Templates/DefaultTF2/resource/ui/spectator.res`, `Templates/DefaultTF2/resource/ui/hudmannvsmachinestatus.res` y el contenedor `HudMannVsMachineStatus` en `Templates/DefaultTF2/scripts/hudlayout.res` (`0, 0, f0, 480`, `PaintBackgroundType "2"`).
  - Registradas **Vista de espectador** (`spectator`, `resource/ui/spectator.res`) y **Mann vs. Machine (MvM)** (`mvm_status`, `resource/ui/hudmannvsmachinestatus.res`) en `HudScreenCatalog.InGameCategory`.
  - Añadidos nombres amigables en español en `HudControlDisplayNames`, soporte de resolución de contenedor desde `scripts/hudlayout.res` y `Spectator` en `RootLockedContainerNames` en `HudScreenParser`, y respaldo de localización (`servermessage`, `game_respawntime_in_secs`, tokens `TF_Spectator_*` y `FreezePanel_Item`) en `Tf2LocalizationService` preservando comentarios, condicionales `[$WIN32]`/`[$X360]` y variantes `_minmode`.
- [x] **Limpieza del menú `Herramientas` (`HudWorkspaceView.xaml`, `HudWorkspaceViewModel.cs`):**
  - Eliminado `"Chat IA (Próximamente)"` junto con `OpenAiChatCommand` / `OpenAiChatAsync`.
- [x] **Flujo guiado de compilación 3D con `studiomdl.exe` (`IStudioMdlCompilerService.cs`, `StudioMdlCompilerService.cs`, `IFilePickerService.cs`, `WpfFilePickerService.cs`, `App.xaml.cs`, `MainViewModel.cs`, `ModelWorkspaceViewModel.cs`, `ModelWorkspaceView.xaml`):**
  - Implementado `IStudioMdlCompilerService` / `StudioMdlCompilerService` en C# puro para detectar automáticamente `bin/x64/studiomdl.exe` o `bin/studiomdl.exe`, resolver la carpeta `-game <ruta_tf>`, validar `.qc` y mallas `.smd`/`.dmx` referenciadas (`$modelname`), generar línea de comandos (`-nop4 -game <tf> <.qc>`) y ejecutar `CompileAsync` asíncronamente transmitiendo `stdout`/`stderr` en tiempo real y copiando los archivos compilados (`.mdl`, `.vvd`, `.dx90.vtx`, `.dx80.vtx`, `.sw.vtx`, `.phy`) al proyecto 3D.
  - Añadidos selectores de archivo nativos (`PickStudioMdlExecutable`, `PickQcFile`) y tarjeta `"COMPILAR .QC (STUDIOMDL)"` en `ModelWorkspaceView.xaml` respetando MVVM estricto, paleta Blanco y Negro con `{DynamicResource}` y aviso claro cuando `studiomdl.exe` no está instalado.

### Verificación

- `HudWorkspaceView.xaml` y `ModelWorkspaceView.xaml` verificados con UTF-8 con BOM (`BOM=True`).
- Nuevas pruebas unitarias en `TF2Studio.Tests/Phase28ExpansionAndScopeTests.cs` (catálogo `spectator` / `mvm_status`, carga *minmode*, localización de vista previa, guardado *lossless* con `[$WIN32]`/`[$X360]`/comentarios/`scripts/hudlayout.res`, ausencia de marcador `"Chat IA"` y detección/validación/argumentos en `StudioMdlCompilerService`).
- `dotnet build TF2Studio.slnx --no-restore --disable-build-servers -m:1`: **0 advertencias, 0 errores**.
- `dotnet test TF2Studio.slnx --no-build --disable-build-servers -m:1`: **226/226 pruebas superadas** (`0` con error, `0` omitidas).

---

## Fase 29 — Responsividad UI/UX y Paneles Colapsables (`feat/expansion-y-cierre-alcance`)

### Cambios realizados

- [x] **Estado responsivo y paneles laterales colapsables en ViewModels (`WorkspaceResponsiveState.cs`, `ResponsiveWidthBehavior.cs`, `HudWorkspaceViewModel.cs`, `ModelWorkspaceViewModel.cs`):**
  - Añadido `WorkspaceResponsiveState` en `TF2Studio.Application` y comportamiento adjunto `ResponsiveWidthBehavior` para propagar `ViewportWidth` sin code-behind y activar `IsCompactHeader` por debajo de `1120 px`.
  - Añadidas propiedades `IsLeftPanelCollapsed`, `IsRightPanelCollapsed`, `IsCompactHeader` y comandos `ToggleLeftPanelCommand` / `ToggleRightPanelCommand` tanto en `HudWorkspaceViewModel` como en `ModelWorkspaceViewModel`.
- [x] **Cabecera, paneles colapsables y dock flotante responsivos en `HudWorkspaceView.xaml`:**
  - Reestructurada la cabecera superior en un `Grid` con columna izquierda adaptable (recorte limpio en `Project.Name` con `ToolTip`) para evitar superposiciones sobre menús, y compacto automático a ícono + `ToolTip` en `Tema`, `Deshacer` y `Rehacer` en ventanas estrechas (`960×640`).
  - Añadidos botones discretos para minimizar los paneles izquierdo y derecho junto con pestañas flotantes en los bordes del lienzo (`Panel` e `Inspector`) para restaurarlos en un clic, además de ajuste de ancho en modo compacto.
  - Reemplazado el contenedor rígido del dock flotante inferior (y de alineación múltiple) por `WrapPanel` centrado para que `Zoom` y el selector `16:9 / 16:10 / 4:3` nunca queden recortados.
- [x] **Layout fluido en `ModelWorkspaceView.xaml`, `HomeView.xaml`, `ModelSelectorView.xaml` y `MainWindow.xaml`:**
  - Ajustadas las columnas de `ModelWorkspaceView.xaml` con paneles laterales colapsables/compactables (`Width="Auto"` + `MinWidth="320"` central), pestañas flotantes (`Modelos` y `Acciones`), `HorizontalScrollBarVisibility="Disabled"`, `TextWrapping="Wrap"` en avisos y `ToolTip` en rutas largas (`StudioMdlPath`, `SelectedQcFilePath`, `RelativeMdlPath`).
  - Revisadas `HomeView.xaml` (botones adaptables con `TextWrapping="Wrap"` y `ScrollViewer`) y `ModelSelectorView.xaml` (tarjetas fluidas `*` dentro de `ScrollViewer` en lugar de anchos fijos `350`), y establecido `MinWidth="860"` / `MinHeight="560"` en `MainWindow.xaml`.

### Verificación

- `MainWindow.xaml`, `HomeView.xaml`, `ModelSelectorView.xaml`, `HudWorkspaceView.xaml` y `ModelWorkspaceView.xaml` verificados con UTF-8 con BOM (`BOM=True`).
- Nuevas pruebas unitarias en `TF2Studio.Tests/Phase29ResponsiveUiTests.cs` (`WorkspaceResponsiveState`, propiedades/comandos de colapso y modo compacto en ViewModels, codificación BOM, `MinWidth="860"` / `MinHeight="560"` y estructura fluida de las vistas).
- `dotnet build TF2Studio.slnx --no-restore --disable-build-servers -m:1`: **0 advertencias, 0 errores**.
- `dotnet test TF2Studio.slnx --no-build --disable-build-servers -m:1`: **229/229 pruebas superadas** (`0` con error, `0` omitidas).

---

## Fase 30 — Ocultamiento correcto de `FindAGameButton` / `MMDashboard` sobre pantalla de carga (`feat/expansion-y-cierre-alcance`)

### Diagnóstico raíz

- En `Templates/DefaultTF2/resource/ui/matchmakingdashboard.res`, `toonhud/resource/ui/matchmakingdashboard.res` y `jullxhud/resource/ui/matchmakingdashboard.res`, `TopBar` usa `"pinCorner" "2"` (`PIN_BOTTOMLEFT`) y `"autoResize" "1"`, mientras `FindAGameButton` usa `"pinCorner" "3"` (`PIN_BOTTOMRIGHT`) y `MMDashboard` usa `"collapsed_height" "0"` para deslizarse y ocultarse cuando TF2 colapsa la cabecera en pantalla de carga o en partida.
- `HudScreenParser` sobrescribía `"pinCorner"` y `"autoResize"` de `TopBar` (y `pinCorner` de `FindAGameButton`) a `"0"` tanto en `SyncMatchmakingDashboardBounds` como en `ClearAnchoringOnManualMove`, impidiendo el colapso nativo en VGUI2.
- Además, al mover `FindAGameButton` / `TopBar` hacia abajo (`ypos > 0` o `tall > 35`), `SyncMatchmakingDashboardBounds` forzaba `"zpos" "2"` en `MMDashboard` incluso cuando `mainmenuoverride.res` no tiene un fondo opaco (estilo `jullxhud`, donde corresponde `"zpos" "-1"`), y en HUDs derivados de `Templates/DefaultTF2/` dejaba `TFStatsSummary` (`resource/ui/statsummary.res`) en `zpos` implícito `0` por debajo de `MMDashboard` (`"2"`).

### Cambios realizados

- [x] **Preservación de anclaje VGUI2 y orden `zpos` inteligente (`HudScreenParser.cs`):**
  - Preservados `"pinCorner" "2"` y `"autoResize" "1"` en `TopBar` (y `"pinCorner" "3"` / `"autoResize" "0"` en sus hijos como `FindAGameButton`) manteniendo `"mouseinputenabled" "1"` y `"collapsed_height" "0"` en `MMDashboard`.
  - Calculado `zpos` contextual de `MMDashboard` (`ResolveMovedMatchmakingDashboardZPos`): usa `"-1"` cuando `mainmenuoverride.res` carece de `Background`/`ColorOverlay` activos (estilo `jullxhud`) o `"2"` cuando existen para seguir visible y clicable sobre fondos estacionales/personalizados.
- [x] **Prioridad de `TFStatsSummary` en pantalla de carga (`HudScreenService.cs`):**
  - Añadido `SyncStatSummaryZOrderForMatchmakingDashboardAsync` al guardar `matchmakingdashboard.res`: cuando `MMDashboard` está desplazado/expandido con `zpos >= 0`, garantiza sin pérdida en `resource/ui/statsummary.res` que `TFStatsSummary` tenga `zpos >= 10` (por encima de `MMDashboard`), dejando intacto `statsummary.res` en cualquier otro caso.

### Verificación

- Actualizadas aserciones de `TopBar`/`FindAGameButton` en `TF2Studio.Tests/Phase17LockHideAndTopBarTests.cs` y añadidas pruebas dedicadas en `TF2Studio.Tests/Phase30FindAGameLoadingScreenTests.cs` (plantilla base con `mainmenuoverride.res` + `statsummary.res`, esquema `jullxhud` sin `Background` con recuperación de `pinCorner="2"` y edición horizontal en barra superior).
- `dotnet build TF2Studio.slnx --no-restore --disable-build-servers -m:1`: **0 advertencias, 0 errores**.
- `dotnet test TF2Studio.slnx --no-build --disable-build-servers -m:1`: **232/232 pruebas superadas** (`0` con error, `0` omitidas).

---

## Fase 31 — Sonidos Globales de Botones (`Hover` y `Clic`) (`feat/expansion-y-cierre-alcance`)

### Cambios realizados

- [x] **Modelo y persistencia en `.tf2studio.json` (`ProjectExtrasConfig.cs`):**
  - Añadidas `ButtonHoverWavPath` (`sound/ui/buttonrollover.wav`) y `ButtonClickWavPath` (`sound/ui/buttonclick.wav`) en `HitsoundSettings` (con clonación en `Clone()`).
- [x] **Validación, auto-conversión PCM 16-bit, exportación y restauración (`Tf2AudioAssetService.cs`, `HudScreenService.cs`):**
  - Generalizado `Tf2AudioAssetService` con `Tf2AudioSlot` (`Hitsound`, `Killsound`, `ButtonHover`, `ButtonClick`) y rutas `ButtonHoverRelativePath` (`sound/ui/buttonrollover.wav`) / `ButtonClickRelativePath` (`sound/ui/buttonclick.wav`) manteniendo retrocompatibilidad de sobrecargas previas.
  - Reutilizado el conversor a WAV PCM 16-bit (`44100/22050/11025 Hz`) al importar, reproducción en memoria (`BuildPreviewWavBytes` / `SoundPlayer`), y eliminación limpia de `sound/ui/` al restaurar original.
  - Añadidos ambos archivos a `ValidateHudForExportAsync` y `CleanOrphanedMediaAndAudioFiles` en `HudScreenService.cs` para garantizar su copia dentro de `tf/custom/<hud>/sound/ui/` y su limpieza en `Instalar en TF2` al restaurar originales.
- [x] **UI Blanco y Negro y ViewModel (`ProjectExtrasViewModel.cs`, `ProjectExtrasWindow.xaml`):**
  - Añadida tarjeta `"Sonidos globales de botones (Hover y Clic)"` en la pestaña *Sonidos* con botones **Elegir .wav...**, **▶ Probar** y **Restaurar original** para Hover y Clic, estado de compatibilidad y nota sobre aplicación en menús y comportamiento en servidores `sv_pure 1`.

### Verificación

- `ProjectExtrasWindow.xaml` verificado con UTF-8 con BOM (`BOM=True`).
- Añadidas pruebas unitarias en `TF2Studio.Tests/Phase31ButtonSoundsTests.cs` (auto-conversión a PCM 16-bit 44100 Hz y guardado en `sound/ui/buttonrollover.wav` y `sound/ui/buttonclick.wav`, persistencia en `.tf2studio.json`, exportación a `tf/custom/<hud>/sound/ui/` y limpieza al restaurar original).
- `dotnet build TF2Studio.slnx --no-restore --disable-build-servers -m:1`: **0 advertencias, 0 errores**.
- `dotnet test TF2Studio.slnx --no-build --disable-build-servers -m:1`: **235/235 pruebas superadas** (`0` con error, `0` omitidas).

---

## Fase 32 — Vista Previa Real VPK y Estado Visual Atenuado en Sonidos (`feat/expansion-y-cierre-alcance`)

### Cambios realizados

- [x] **Vista previa real desde `tf2_sound_misc_dir.vpk` y reproducción segura (`Tf2AudioAssetService.cs`, `WaveAudioPreviewService.cs`, `ProjectExtrasViewModel.cs`, `HudWorkspaceViewModel.cs`):**
  - Añadidos `HasCustomProjectAudio`, `CanPlayPreview` y `ResolveAudioBytesForPreview` en `Tf2AudioAssetService` para resolver sonidos personalizados del proyecto o extraer bajo demanda los `.wav` originales desde `tf2_sound_misc_dir.vpk` (`sound/ui/hitsound.wav`, `sound/ui/killsound.wav`, `sound/ui/buttonrollover.wav`, `sound/ui/buttonclick.wav`).
  - Integrado `ITf2InstallationService` + `VpkDirectoryReader.ReadEntryBytes` en `ProjectExtrasViewModel` eliminando el tono sintetizado de relleno y manteniendo el `MemoryStream` / `SoundPlayer` vivos en `WaveAudioPreviewService` hasta iniciar otra reproducción o cerrar la ventana (con error explícito si el buffer no es WAV PCM válido).
- [x] **Estados habilitado/atenuado claros en UI (`Controls.xaml`, `ProjectExtrasWindow.xaml`):**
  - Añadido trigger `IsEnabled="False"` con `Opacity="0.38"` en `PrimaryActionButtonStyle`, `SecondaryActionButtonStyle` y `PillToolButtonStyle` en `Controls.xaml`.
  - Vinculados `Quitar` (`HasHitsound` / `HasKillsound`), `Restaurar original` (`HasButtonHoverSound` / `HasButtonClickSound`) y `▶ Escuchar` / `▶ Probar` (`CanPlayHitsoundPreview` / `CanPlayKillsoundPreview` / `CanPlayButtonHoverPreview` / `CanPlayButtonClickPreview` con `ToolTip` dinámico).
  - Atenuados (`Opacity="0.45"`, `IsEnabled="False"`) los bloques de sliders de Hitsound y Killsound cuando `Activado` está desmarcado.

### Verificación

- `ProjectExtrasWindow.xaml` y `Controls.xaml` verificados con UTF-8 con BOM (`BOM=True`).
- Ampliadas las pruebas unitarias en `TF2Studio.Tests/Phase31ButtonSoundsTests.cs` (`CanPlayPreview`, `HasCustomProjectAudio`, respaldo desde VPK y generación de `tf_dingalingaling "1"` / `tf_dingalingaling_lasthit "1"` en `tf2studio_base.cfg` con PCM 16-bit).
- `dotnet build TF2Studio.slnx --no-restore --disable-build-servers -m:1`: **0 advertencias, 0 errores**.
- `dotnet test TF2Studio.slnx --no-build --disable-build-servers -m:1`: **236/236 pruebas superadas** (`0` con error, `0` omitidas).

---

## Fase 33 — Blindaje de Ciclo de Vida y `DialogResult` en Ventanas Modales (`feat/expansion-y-cierre-alcance`)

### Causa raíz localizada

- `GlobalSettingsWindow.xaml.cs` se suscribía a `HudWorkspaceViewModel.GlobalSettingsCloseRequested` (instancia viva durante toda la sesión del workspace HUD) y **ninguna** de las 9 ventanas modales (`*.xaml.cs`) desuscribía el evento de cierre del ViewModel al cerrarse la ventana (`Closed`). Al abrir **Ajustes globales** por segunda vez, el callback seguía apuntando a la ventana ya cerrada y ejecutaba `DialogResult = accepted; Close();` sobre una instancia cerrada, provocando `System.InvalidOperationException`.
- Adicionalmente, todas las ventanas modales llamaban a `DialogResult = accepted;` seguido de un `Close()` redundante y sin control de reentrancia ni verificación de estado modal activo (`IsLoaded && IsVisible && ComponentDispatcher.IsThreadModal`).

### Cambios realizados

- [x] **Máquina de estados pura de cierre modal (`TF2Studio.Application/Common/ModalDialogCloseGuard.cs`):**
  - Centraliza la protección ante cierres duplicados (`HasHandledClose`), ventanas no cargadas/ocultas, cierres en progreso o ya cerradas (`IsClosing`/`IsClosed`) y distinción entre `SetDialogResult` (modal activo) y `CloseWindow` (no modal).
- [x] **Enlazador compartido del ciclo de vida WPF (`TF2Studio.App/Views/ModalDialogLifecycle.cs`):**
  - Adjunta `DataContextChanged`, `Closing` y `Closed` en una única ruta compartida: verifica `window.IsLoaded && window.IsVisible && ComponentDispatcher.IsThreadModal`, asigna `DialogResult` una sola vez sin `Close()` redundante (con respaldo a `Close()` si captura `InvalidOperationException` o si no es modal) y desuscribe todos los eventos de ventana y del ViewModel en `Closed`.
- [x] **Migración de las 9 ventanas modales y limpieza en `WpfDialogService`:**
  - Actualizadas `GlobalSettingsWindow.xaml.cs`, `ProjectExtrasWindow.xaml.cs`, `ElementDetailWindow.xaml.cs`, `ClientSchemeEditorWindow.xaml.cs`, `ColorPickerWindow.xaml.cs`, `ConfirmDeleteWindow.xaml.cs`, `CreateProjectWindow.xaml.cs`, `ExportHudWindow.xaml.cs` y `RenameProjectWindow.xaml.cs` a `ModalDialogLifecycle.Attach<...>` manteniendo code-behind libre de lógica de negocio y el `StopAudioPreview()` en `ProjectExtrasWindow.OnClosing`.
  - Desuscrito el manejador temporal `window.Closing` en `WpfDialogService.ShowProjectExtrasDialogAsync`.

### Verificación

- Añadidas pruebas unitarias y de contrato en `TF2Studio.Tests/Phase32ModalDialogLifecycleTests.cs` (`6` casos cubriendo `ModalDialogCloseGuard` y verificación sobre las 9 ventanas modales).
- `dotnet build TF2Studio.slnx --no-restore --disable-build-servers -m:1`: **0 advertencias, 0 errores**.
- `dotnet test TF2Studio.slnx --no-build --disable-build-servers -m:1`: **242/242 pruebas superadas** (`0` con error, `0` omitidas).

---

## Fase 34 — Soporte Completo e Integrado de Fuentes Personalizadas (`.ttf` / `.otf`) (`feat/expansion-y-cierre-alcance`)

### Cambios realizados

- [x] **Importación lossless, registro `CustomFontFiles` y estilos `Fonts` (`ClientSchemeService.cs`):**
  - Añadidos `GetProjectCustomFonts` (`resource/fonts/` + `CustomFontFiles` no nativas), `TryMatchProjectCustomFont`, `ImportCustomFont` (copia segura a `resource/fonts/<archivo_seguro>.ttf|.otf` evitando duplicados por contenido), `RegisterCustomFontFile` (siguiente índice numérico disponible con `"font"` y `"name"` real), `EnsureCustomSchemeFontStyle` (`TF2StudioCustom_<Nombre>_<Tamaño>` preservando tamaño/peso en `Fonts`) y vinculación en `ApplyGlobalSettings`.
- [x] **Estado unificado MVVM para selectores de fuente (`CustomFontSelectorState.cs`, `CustomFontSectionControl.xaml(.cs)`):**
  - Añadida la opción `Personalizada` en el índice `0` de los `ComboBox` principales (`AvailableFonts`, `AvailableGlobalFontFamilies`, `AvailableFamilies`) justo antes de las opciones TF2.
  - Añadido bloque colapsable reutilizable en **Inspector derecho** ([HudWorkspaceView.xaml](file:///C:/Users/luisi/source/repos/TF2Studio/TF2Studio.App/Views/HudWorkspaceView.xaml)), **Editar en detalle...** ([ElementDetailWindow.xaml](file:///C:/Users/luisi/source/repos/TF2Studio/TF2Studio.App/Views/ElementDetailWindow.xaml)), **Ajustes globales del HUD** ([GlobalSettingsWindow.xaml](file:///C:/Users/luisi/source/repos/TF2Studio/TF2Studio.App/Views/GlobalSettingsWindow.xaml)) y **Colores y Fuentes del HUD** ([ClientSchemeEditorWindow.xaml](file:///C:/Users/luisi/source/repos/TF2Studio/TF2Studio.App/Views/ClientSchemeEditorWindow.xaml)), con estado vacío claro (*"Sin fuentes cargadas"*) y botón **Cargar fuente (.ttf / .otf)...**.
- [x] **Extracción real de familia tipográfica y vista previa en vivo (`Tf2FontRegistryService.cs`, `IFilePickerService` / `WpfFilePickerService.cs`):**
  - Añadido `PickCustomFontFile` (`.ttf`/`.otf`), extracción del `FamilyName` real con `System.Windows.Media.GlyphTypeface` y recarga inmediata de `Tf2FontRegistryService` + `CanvasItems` y vista previa de `ClientSchemeEditorViewModel` al importar o cambiar fuente.

### Verificación

- Verificado **UTF-8 con BOM (`BOM=True`)** en `CustomFontSectionControl.xaml`, `HudWorkspaceView.xaml`, `ElementDetailWindow.xaml`, `GlobalSettingsWindow.xaml` y `ClientSchemeEditorWindow.xaml`.
- Añadidas pruebas unitarias en `TF2Studio.Tests/Phase32CustomFontsTests.cs` (`6` casos cubriendo registro lossless en `CustomFontFiles`, creación/reutilización en `Fonts`, `Personalizada` en índice `0` y visibilidad colapsable, copia completa de `resource/fonts/` al exportar/instalar en TF2 y verificación de vistas XAML).
- `dotnet build TF2Studio.slnx --no-restore --disable-build-servers -m:1`: **0 advertencias, 0 errores**.
- `dotnet test TF2Studio.slnx --no-build --disable-build-servers -m:1`: **248/248 pruebas superadas** (`0` con error, `0` omitidas).

---

## Fase 35 — Jerarquía Z Real para `FindAGameButton` / `MainMenuOverride` y Limpieza `*_360/` (`feat/expansion-y-cierre-alcance`)

### Análisis comparativo y causa raíz

- Comparando `Templates/DefaultTF2/`, `toonhud_YA1AXZXF/toonhud/`, `jullxhud/jullxhud/` y el HUD exportado `tf/custom/lolo/`:
  - `Templates/DefaultTF2/` y `toonhud` dejan `MMDashboard` en `ypos "-5"` (`zpos "10001"`): al colapsar a `collapsed_height "0"`, `TopBar` (`pinCorner "2"`, `autoResize "1"`) sube fuera del borde superior de pantalla (`y < 0`), evitando verse en carga.
  - Cuando `MMDashboard` baja (`ypos > 0`, p. ej. `jullxhud` en `"188"`), colapsar a `0` deja `TopBar` dentro de pantalla, por lo que `jullxhud` fija **`MMDashboard` en `zpos "-1"`** (por debajo de GameUI / `LoadingDialog` / `TFStatsSummary` en `zpos >= 0`) y omite `Background`/`ColorOverlay` en `MainMenuOverride`.
  - En `tf/custom/lolo/`, la lógica previa colocaba `MMDashboard` en `zpos "2"` al detectar el bloque `Background` estacional de `DefaultTF2` en `mainmenuoverride.res`, haciendo que `MMDashboard` (`2`) quedara por encima de GameUI / `LoadingDialog` (`0`) durante la pantalla de carga.

### Cambios realizados

- [x] **Jerarquía Z probada (`MainMenuOverride -2` < `MMDashboard -1` < `LoadingDialog/StatSummary >= 0`) en `HudScreenParser.cs` y `HudScreenService.cs`:**
  - En [HudScreenParser.cs](file:///C:/Users/luisi/source/repos/TF2Studio/TF2Studio.HUD/Screens/HudScreenParser.cs), todo `MMDashboard` desplazado/expandido usa **`zpos "-1"`** con `collapsed_height "0"`, `resize_time "0"`, `TopBar` en `pinCorner "2"` / `autoResize "1"` / `mouseinputenabled "1"`.
  - En [HudScreenService.cs](file:///C:/Users/luisi/source/repos/TF2Studio/TF2Studio.HUD/Services/HudScreenService.cs), `SyncMainMenuAndLoadingHierarchyForDashboardAsync` y `SyncMainMenuZOrderWithMovedDashboardAsync` ajustan sin pérdida `MainMenuOverride` a **`zpos "-2"`** cuando `MMDashboard` baja (`zpos -1`) para preservar visibilidad y clic de `FindAGameButton` incluso con fondos estacionales/personalizados en el Menú principal, manteniendo `LoadingDialog` / `TFStatsSummary` en `>= 0` (restaurando `MainMenuOverride` a `"0"` si `MMDashboard` regresa arriba).
- [x] **Exclusión de carpetas oficiales Xbox 360 (`HudImportDiagnostics.cs`):**
  - Añadidas `"build_menu_360"` y `"disguise_menu_360"` a `StandardResourceUiSubfolders` en [HudImportDiagnostics.cs](file:///C:/Users/luisi/source/repos/TF2Studio/TF2Studio.HUD/Screens/HudImportDiagnostics.cs).

### Verificación

- Actualizadas aserciones en `TF2Studio.Tests/Phase17LockHideAndTopBarTests.cs` y ampliado `TF2Studio.Tests/Phase30FindAGameLoadingScreenTests.cs` (`5` casos cubriendo jerarquía `-2 < -1 < 0`, preservación tras editar `mainmenuoverride.res` y exclusión `build_menu_360/` + `disguise_menu_360/`).
- `dotnet build TF2Studio.slnx --no-restore --disable-build-servers -m:1`: **0 advertencias, 0 errores**.
- `dotnet test TF2Studio.slnx --no-build --disable-build-servers -m:1`: **250/250 pruebas superadas** (`0` con error, `0` omitidas).

---

## Fase 36 — Barra de Progreso Visual en Instalación y Exportación (`feat/progreso-instalacion-y-exportacion`)

### Cambios realizados

- [x] **Modelo y reporte real de progreso (`HudScreenService.cs`):**
  - Añadido `HudExportProgress` (`Percentage` `0–100`, `Stage`, `Detail`) y extendidos `IHudScreenService.ExportHudAsync` e `IHudScreenService.InstallToCustomAsync` con parámetro opcional `IProgress<HudExportProgress>? progress = null`.
  - Ejecutadas la validación, respaldo en `Backups/`, copia por archivos (`.res`, `materials/`, `resource/fonts/`, `sound/`, `cfg/`, `scripts/`) y limpieza/migración `sv_pure` en segundo plano (`Task.Run`) emitiendo porcentajes monótonos reales de `0` a `100` sin bloquear la UI.
- [x] **Barra de progreso Blanco y Negro en `ExportHudWindow` y `HudWorkspaceView` (`Controls.xaml`, `ExportHudViewModel.cs`, `ExportHudWindow.xaml`, `HudWorkspaceViewModel.cs`, `HudWorkspaceView.xaml`):**
  - Añadido `MonoProgressBarStyle` en [Controls.xaml](file:///C:/Users/luisi/source/repos/TF2Studio/TF2Studio.App/Themes/Controls.xaml) usando exclusivamente `{DynamicResource}` (`SurfaceInputBrush`, `BorderBrush`, `AccentBrush`).
  - Añadidas `IsExporting`, `ExportProgressPercentage` y `ExportProgressStage` en [ExportHudViewModel.cs](file:///C:/Users/luisi/source/repos/TF2Studio/TF2Studio.App/ViewModels/ExportHudViewModel.cs) con tarjeta de progreso en [ExportHudWindow.xaml](file:///C:/Users/luisi/source/repos/TF2Studio/TF2Studio.App/Views/ExportHudWindow.xaml), deshabilitando todos los botones de acción durante la operación y mostrando el resumen/ruta instalada al terminar.
  - Añadidas `IsInstallingToTf2`, `InstallProgressPercentage` y `InstallProgressStage` en [HudWorkspaceViewModel.cs](file:///C:/Users/luisi/source/repos/TF2Studio/TF2Studio.App/ViewModels/HudWorkspaceViewModel.cs) bloqueando doble clic en `InstallToTf2DirectCommand`, junto con el indicador flotante discreto en [HudWorkspaceView.xaml](file:///C:/Users/luisi/source/repos/TF2Studio/TF2Studio.App/Views/HudWorkspaceView.xaml).

### Verificación

- Verificado **UTF-8 con BOM (`BOM=True`)** en `Controls.xaml`, `ExportHudWindow.xaml` y `HudWorkspaceView.xaml`.
- Añadidas pruebas unitarias en `TF2Studio.Tests/Phase33ExportInstallProgressTests.cs` (`3` casos cubriendo avance monótono `0–100` en exportación, instalación nueva y sobrescritura con `Backups/`, y verificación de vistas XAML con BOM).
- `dotnet build TF2Studio.slnx --no-restore --disable-build-servers -m:1`: **0 advertencias, 0 errores**.
- `dotnet test TF2Studio.slnx --no-build --disable-build-servers -m:1`: **253/253 pruebas superadas** (`0` con error, `0` omitidas).

---

## Fase 37 — Editor de Bordes de `ClientScheme.res` y Asignación Directa (`feat/editor-bordes-clientscheme`)

### Cambios realizados

- [x] **Lectura modular `#base` y API completa de `Borders` en `TF2Studio.HUD` (`VdfNode.cs`, `HudScreenService.cs`, `ClientSchemeService.cs`):**
  - Añadida `VdfDocument.BaseDocuments` y carga recursiva de esquemas modulares (`#base "clientscheme_borders.res"`, `clientscheme_colors.res`, etc.) en [HudScreenService.cs](file:///C:/Users/luisi/source/repos/TF2Studio/TF2Studio.HUD/Services/HudScreenService.cs) sin aplanar directivas `#base`, comentarios ni entradas no editadas.
  - Implementados `ListBorders`, `ListBorderNames`, `UpdateBorder` y `CreateOrDuplicateBorder` en [ClientSchemeService.cs](file:///C:/Users/luisi/source/repos/TF2Studio/TF2Studio.HUD/Scheme/ClientSchemeService.cs), con soporte completo para cajas sólidas/redondeadas (`backgroundtype "0"/"2"`, `backgroundcolor`/`color`), marcos de 4 líneas (`Left`/`Right`/`Top`/`Bottom` con relleno opcional) e imágenes 9-slice / textura tintable (`bordertype "scalable_image"`, `image "White"` o `.vtf`, `src_corner_*`, `draw_corner_*`, `inset`) y resolución de claves simbólicas de `Colors` y RGBA de 4 componentes.
  - Ampliado `ResolveBorderPreview` (y [HudCanvasItemViewModel.cs](file:///C:/Users/luisi/source/repos/TF2Studio/TF2Studio.App/ViewModels/HudCanvasItemViewModel.cs)) para reflejar rellenos de borde y grosores exactos (`0` px en `White` sin contorno falso) en la vista previa del lienzo.
- [x] **Nueva pestaña `Bordes` en `ClientSchemeEditorWindow` (`ClientSchemeEditorViewModel.cs`, `ClientSchemeEditorWindow.xaml`):**
  - Añadidos `SchemeBorderItemViewModel`, filtro por texto + toggle global de estilos, creación (**Nuevo borde**) y duplicación (**Duplicar**), selector visual de tipo de borde, esquinas redondeadas, colores de relleno/contorno (clave simbólica editable + selector RGBA), grosor, `inset`, soporte PNG 9-slice / `"White"` con controles `src_corner`/`draw_corner`, y vista previa en vivo sobre fondo oscuro y superficie contrastada con paleta Blanco y Negro `{DynamicResource}`.
- [x] **Asignación directa en Inspector derecho y Modal de detalle (`HudWorkspaceViewModel.cs`, `HudWorkspaceView.xaml`, `ElementDetailViewModel.cs`, `ElementDetailWindow.xaml`):**
  - Añadido selector editable `Borde (ClientScheme.res)` (`InspectorSupportsBorder` / `SupportsBorder`) y convertidos `border_default` / `border_armed` (`SupportsButtonStates`) a `ComboBox` editables alimentados con `AvailableBorders` (`NoBorder` + bordes de `ClientScheme.res`), sincronizando inmediatamente el lienzo e Inspector al aplicar cambios en `ClientSchemeEditorWindow`.

### Verificación

- Verificado **UTF-8 con BOM (`BOM=True`)** en [ClientSchemeEditorWindow.xaml](file:///C:/Users/luisi/source/repos/TF2Studio/TF2Studio.App/Views/ClientSchemeEditorWindow.xaml), [HudWorkspaceView.xaml](file:///C:/Users/luisi/source/repos/TF2Studio/TF2Studio.App/Views/HudWorkspaceView.xaml) y [ElementDetailWindow.xaml](file:///C:/Users/luisi/source/repos/TF2Studio/TF2Studio.App/Views/ElementDetailWindow.xaml).
- Añadidas pruebas unitarias en [Phase34SchemeBordersTests.cs](file:///C:/Users/luisi/source/repos/TF2Studio/TF2Studio.Tests/Phase34SchemeBordersTests.cs) (`5` casos: carga modular `#base` y colores simbólicos, actualización sin pérdida preservando `#base` y comentarios, creación/duplicación y tipos `LineSides` / `ScalableImage`, persistencia de `border`/`border_default`/`border_armed` en `.res`, y verificación BOM UTF-8).
- `dotnet build TF2Studio.slnx --no-restore --disable-build-servers -m:1`: **0 advertencias, 0 errores**.
- `dotnet test TF2Studio.slnx --no-build --disable-build-servers -m:1`: **258/258 pruebas superadas** (`0` con error, `0` omitidas).

---

## Fase 38 — Corrección de `TargetID` y Contenedor `CMainTargetID` en Juego (`feat/editor-bordes-clientscheme`)

### Diagnóstico raíz (inspección de `tf/custom/lolo` vs `Templates/DefaultTF2/`)

- En `tf/custom/lolo`, `CMainTargetID` en `scripts/hudlayout.res` (`xpos "c-81"`, `ypos "326"`, `wide "340"`, `tall "58"`) no formaba parte de `AutoExpandableParentContainerNames` en [HudScreenParser.cs](file:///C:/Users/luisi/source/repos/TF2Studio/TF2Studio.HUD/Screens/HudScreenParser.cs): al mover hijos en el lienzo, `TargetNameLabel` (`xpos "-132"`, `ypos "-83"`), `TargetIDBG` (`xpos "-39"`, `ypos "-59"`), `TargetDataLabel` (`ypos "67"`) y `SpectatorGUIHealth` (`xpos "-66"`) quedaron 100% fuera de `[0..340, 0..58]`, provocando que Source Engine VGUI2 recortara por completo el panel dentro de TF2.
- Adicionalmente, `TargetIDBG_Spec_Blue` y `TargetIDBG_Spec_Red` habían recibido `"tf2studio_hidden" "1"` (`enabled "0"`, `alpha "0"`, `wide "0"`, `tall "0"`, `xpos "9999"`), y `SyncHudLayoutContainer` no reforzaba `"enabled" "1"`, `"alpha" "255"` ni dimensiones mínimas positivas al guardar `CMainTargetID` en `scripts/hudlayout.res`.

### Cambios realizados

- [x] **Auto-expansión, rebasado sin recorte y guardado seguro de `CMainTargetID` ([HudScreenParser.cs](file:///C:/Users/luisi/source/repos/TF2Studio/TF2Studio.HUD/Screens/HudScreenParser.cs)):**
  - Añadido `"CMainTargetID"` a `AutoExpandableParentContainerNames` y ampliado `ComputeEnclosingContainerRect` para abarcar hijos activos y dinámicos (`TargetNameLabel`, `TargetDataLabel`, `TargetIDBG`, `MoveableSubPanel`, `SpectatorGUIHealth`, `AmmoIcon`, `KillStreakIcon`) sin inflar `CMainTargetID` por el buffer de texto `"640"` de los `Label` (incluyendo `*_minmode`).
  - Reforzado `SyncHudLayoutContainer` para mantener dimensiones positivas válidas (`wide`, `tall`), preservar `visible` (`"0"` de fábrica) y garantizar `"enabled" "1"` y `"alpha" "255"` en `CMainTargetID` dentro de `scripts/hudlayout.res` (conservando intactos `CSpectatorTargetID` y `CSecondaryTargetID`).
- [x] **Blindaje contra ocultación accidental de contenedores `hudlayout.res` ([HudWorkspaceViewModel.cs](file:///C:/Users/luisi/source/repos/TF2Studio/TF2Studio.App/ViewModels/HudWorkspaceViewModel.cs), [ElementDetailViewModel.cs](file:///C:/Users/luisi/source/repos/TF2Studio/TF2Studio.App/ViewModels/ElementDetailViewModel.cs)):**
  - Evitado que alternar `Visible` sobre un contenedor `IsHudLayoutContainer` (`CMainTargetID`) marque `IsHiddenByUser = true`; controles nativos con `"visible" "0"` de fábrica solo reciben neutralización si el usuario los oculta explícitamente (`IsHiddenByUser`).

### Verificación

- Añadida suite en [Phase35TargetIdVisibilityAndLayoutTests.cs](file:///C:/Users/luisi/source/repos/TF2Studio/TF2Studio.Tests/Phase35TargetIdVisibilityAndLayoutTests.cs) (`2` casos: preservación de `"enabled" "1"` / cotas en controles `"visible" "0"` de fábrica + expansión de `CMainTargetID` y rebasado sin recorte de hijos; y saneamiento automático de un layout tipo `lolo` con hijos en coordenadas negativas/fuera de área).
- `dotnet build TF2Studio.slnx --no-restore --disable-build-servers -m:1`: **0 advertencias, 0 errores**.
- `dotnet test TF2Studio.slnx --no-build --disable-build-servers -m:1`: **260/260 pruebas superadas** (`0` con error, `0` omitidas).

---

## Fase 39 — Transparencia Alpha PNG/VTF, Mira del HUD en `hudlayout.res` y Tamaño Rápido de Fuente (`feat/editor-bordes-clientscheme`)

### Cambios realizados

- [x] **PNGs transparentes sin fondo negro en TF2 ([PngDecoder.cs](file:///C:/Users/luisi/source/repos/TF2Studio/TF2Studio.HUD/Materials/PngDecoder.cs), [VtfGenerator.cs](file:///C:/Users/luisi/source/repos/TF2Studio/TF2Studio.HUD/Materials/VtfGenerator.cs), [HudScreenParser.cs](file:///C:/Users/luisi/source/repos/TF2Studio/TF2Studio.HUD/Screens/HudScreenParser.cs)):**
  - Añadido soporte del chunk `tRNS` para PNGs RGB (`colorType = 2`, 8 y 16 bits) y escala de grises (`colorType = 0`), manteniendo intactos los RGBA (`6`) e indexados `PLTE+tRNS` (`3`).
  - Añadido flag `TEXTUREFLAGS_EIGHTBITALPHA` (`0x2000`, `DefaultUiFlags = 0x0000230C`) en la cabecera VTF v7.2, reescalado bilineal premultiplicado por alpha para evitar halos oscuros y `"$nolod" "1"` en `.vmt` (`UnlitGeneric` con `"$translucent" "1"`, `"$vertexalpha" "1"`, `"$vertexcolor" "1"`, `"$ignorez" "1"`).
  - Forzado `"paintbackground" "0"` cuando se asigna una imagen PNG a un `ImagePanel` (`PlayerStatusHealthImage`, etc.) sin fondo explícito elegido por el usuario ([HudScreenParser.cs](file:///C:/Users/luisi/source/repos/TF2Studio/TF2Studio.HUD/Screens/HudScreenParser.cs), [HudWorkspaceViewModel.cs](file:///C:/Users/luisi/source/repos/TF2Studio/TF2Studio.App/ViewModels/HudWorkspaceViewModel.cs), [ElementDetailViewModel.cs](file:///C:/Users/luisi/source/repos/TF2Studio/TF2Studio.App/ViewModels/ElementDetailViewModel.cs)).
- [x] **Mira personalizada del HUD visible y centrada en TF2 ([HudCrosshairService.cs](file:///C:/Users/luisi/source/repos/TF2Studio/TF2Studio.HUD/Services/HudCrosshairService.cs), [ClientSchemeService.cs](file:///C:/Users/luisi/source/repos/TF2Studio/TF2Studio.HUD/Scheme/ClientSchemeService.cs)):**
  - Reemplazado `cs-0.5` / `proportionaltoparent "1"` por coordenadas reales centradas compatibles con la raíz `HudLayout` (`xpos "c-30"`, `ypos "c-30"`, `wide "60"`, `tall "60"`, `zpos "10"`, `visible "1"`, `enabled "1"`, `textAlignment "center"`).
  - Añadido `EnsureCrosshairFontStyle` en `ClientSchemeService` para registrar y actualizar `TF2StudioCrosshairFont` dentro de `resource/clientscheme.res` (`Fonts`) con el `"tall"` exacto elegido por el usuario.
- [x] **Tamaño rápido (px) en fuente personalizada y prevención de desbordes en Medic ([CustomFontSelectorState.cs](file:///C:/Users/luisi/source/repos/TF2Studio/TF2Studio.HUD/Scheme/CustomFontSelectorState.cs), [CustomFontSectionControl.xaml](file:///C:/Users/luisi/source/repos/TF2Studio/TF2Studio.App/Controls/CustomFontSectionControl.xaml), [HudWorkspaceView.xaml](file:///C:/Users/luisi/source/repos/TF2Studio/TF2Studio.App/Views/HudWorkspaceView.xaml)):**
  - Añadida propiedad `CustomFontSize` y caja numérica compacta **Tamaño (px)** junto al selector personalizado (visible en Inspector derecho, *Editar en detalle...* y *Ajustes globales*; oculta con `ShowFontSize="False"` en *Colores y Fuentes del HUD*), actualizando `"tall"` en `ClientScheme.res` y refrescando el lienzo al instante.
  - Reducido `Padding` de `IsTextKind` en lienzo a `1,0` y añadido `HudScreenParser.EnsureMedicLabelFitsFontHeight` para expandir `ChargeLabel` e `IndividualChargesLabel` en `hudmediccharge.res` (y su contenedor `HudMedicCharge` en `hudlayout.res`) al usar fuentes grandes o anchas.

### Verificación

- Verificado **UTF-8 con BOM (`BOM=True`)** en [CustomFontSectionControl.xaml](file:///C:/Users/luisi/source/repos/TF2Studio/TF2Studio.App/Controls/CustomFontSectionControl.xaml), [HudWorkspaceView.xaml](file:///C:/Users/luisi/source/repos/TF2Studio/TF2Studio.App/Views/HudWorkspaceView.xaml) y [ClientSchemeEditorWindow.xaml](file:///C:/Users/luisi/source/repos/TF2Studio/TF2Studio.App/Views/ClientSchemeEditorWindow.xaml).
- Añadida suite en [Phase36PngAlphaCrosshairAndFontSizeTests.cs](file:///C:/Users/luisi/source/repos/TF2Studio/TF2Studio.Tests/Phase36PngAlphaCrosshairAndFontSizeTests.cs) (`4` casos) y actualizado [Phase21MultiSelectAspectAndCrosshairTests.cs](file:///C:/Users/luisi/source/repos/TF2Studio/TF2Studio.Tests/Phase21MultiSelectAspectAndCrosshairTests.cs).
- `dotnet build TF2Studio.slnx --no-restore --disable-build-servers -m:1`: **0 advertencias, 0 errores**.
- `dotnet test TF2Studio.slnx --no-build --disable-build-servers -m:1`: **264/264 pruebas superadas** (`0` con error, `0` omitidas).

---

## Fase 40 — Formato Nativo `BGRA8888` en VTF, Mira HUD con Respaldo de Glifos y Vista Previa Fiel de `TargetID` (`feat/editor-bordes-clientscheme`)

### Diagnóstico raíz (inspección de `tf/custom/lolo` y VTFs de TF2)

- **Corazón PNG transparente (`heart-minecraft-transparent-pixel-heart-971617_1.vtf`):** Los píxeles decodificados y reescalados eran válidos (`alpha=0` en esquinas y rojo opaco `(213, 0, 0, 255)` en el corazón), pero `VtfGenerator` escribía `fmt=0` (`RGBA8888`) junto con `TEXTUREFLAGS_EIGHTBITALPHA` (`0x230C`), mientras que los VTFs sin compresión de `tf2_textures_dir.vpk` utilizan **`fmt=12` (`BGRA8888`, formato nativo DX9 `D3DFMT_A8R8G8B8`)**.
- **Mira HUD (`TF2StudioCrosshair`):** `TF2StudioCrosshairFont` en `clientscheme.res` heredó `"Minecrafter Alt"` desde `HudFontMediumBold`, cuyo archivo `Minecrafter_Alt.ttf` carece de los glifos `+`, `·`, `⊕` y `¤` (`glyphIdx=0`), y `TF2StudioCrosshair` en `hudlayout.res` omitía `fgcolor_override`, `bgcolor_override` y `paintbackground "0"`.
- **`Target ID` (`targetid.res` + `CMainTargetID`):** `TargetIDBG` mostraba `../hud/color_panel_brown` plano en vez de su borde 9-slice activo de `ClientScheme.res` (`TFFatLineBorderBlueBG` / `TFFatLineBorderRedBG`), `SpectatorGUIHealth` y `KillStreakIcon` no estaban incluidos en `HudPreviewVisibilityPolicy`, y `CMainTargetID` conservaba anchos inflados (`662×183`) al tomar `container.CanvasWidth` como piso de `ClampTargetIdLabelBuffer`.

### Cambios realizados

- [x] **VTF `BGRA8888` DX9 nativo ([VtfGenerator.cs](file:///C:/Users/luisi/source/repos/TF2Studio/TF2Studio.HUD/Materials/VtfGenerator.cs)):**
  - Cambiado `CreateVtfFromRgba` a `ImageFormatBgra8888 = 12` con conversión RGBA→BGRA (`[B, G, R, A]`) y `DefaultUiFlags = 0x0000230C`, manteniendo intacto el decodificador `VtfDecoder.Decode` y la transparencia PNG `RGBA`/`RGB+tRNS`/`PLTE+tRNS`.
- [x] **Fuente de mira HUD compatible con glifos y override de color ([TtfGlyphSupportHelper.cs](file:///C:/Users/luisi/source/repos/TF2Studio/TF2Studio.HUD/Scheme/TtfGlyphSupportHelper.cs), [ClientSchemeService.cs](file:///C:/Users/luisi/source/repos/TF2Studio/TF2Studio.HUD/Scheme/ClientSchemeService.cs), [HudCrosshairService.cs](file:///C:/Users/luisi/source/repos/TF2Studio/TF2Studio.HUD/Services/HudCrosshairService.cs)):**
  - Añadido `TtfGlyphSupportHelper` en C# puro (tabla `cmap` formatos 4 y 12) para detectar si una fuente personalizada en `CustomFontFiles` carece del glifo seleccionado (`+`, `·`, `⊕`, `¤`) y respaldar `TF2StudioCrosshairFont` con `"Verdana"` (Latin-1/ASCII) o `"Segoe UI Symbol"` (`> U+00FF`), eliminando restricciones `"range"`.
  - Añadidos `fgcolor_override`, `bgcolor_override "0 0 0 0"`, `paintbackground "0"`, `paintborder "0"` y `auto_wide_tocontents "0"` al bloque `TF2StudioCrosshair`.
- [x] **Vista previa fiel de `Target ID` y compacidad de `CMainTargetID` ([HudPreviewVisibilityPolicy.cs](file:///C:/Users/luisi/source/repos/TF2Studio/TF2Studio.HUD/Screens/HudPreviewVisibilityPolicy.cs), [HudCanvasItemViewModel.cs](file:///C:/Users/luisi/source/repos/TF2Studio/TF2Studio.App/ViewModels/HudCanvasItemViewModel.cs), [HudScreenParser.cs](file:///C:/Users/luisi/source/repos/TF2Studio/TF2Studio.HUD/Screens/HudScreenParser.cs)):**
  - Incluidos `SpectatorGUIHealth` (con fallback `"125"`) y `KillStreakIcon` en `KeyHiddenPreviewIds`.
  - Resuelto el borde real 9-slice activo de `TargetIDBG` (`TFFatLineBorderBlueBG` / `TFFatLineBorderRedBG` o borde elegido en `ClientScheme.res`, más soporte 9-slice `src_corner_*` / `draw_corner_*` en `CTFImagePanel`) evitando que `color_panel_brown` plano tape el marco.
  - Ajustado `ComputeEnclosingContainerRect` para `CMainTargetID` excluyendo overlays contextuales (`TargetIDBG_Spec_*`) y `AmmoIcon` no visibles, y acotando el buffer `"640"` de `TargetNameLabel` contra el ancho útil real del contenido (`252–360 px`) para re-compactar contenedores previamente inflados.

### Verificación

- Actualizados y ampliados [VtfMaterialTests.cs](file:///C:/Users/luisi/source/repos/TF2Studio/TF2Studio.Tests/VtfMaterialTests.cs), [Phase18ProjectExtrasTests.cs](file:///C:/Users/luisi/source/repos/TF2Studio/TF2Studio.Tests/Phase18ProjectExtrasTests.cs), [Phase35TargetIdVisibilityAndLayoutTests.cs](file:///C:/Users/luisi/source/repos/TF2Studio/TF2Studio.Tests/Phase35TargetIdVisibilityAndLayoutTests.cs) y [Phase36PngAlphaCrosshairAndFontSizeTests.cs](file:///C:/Users/luisi/source/repos/TF2Studio/TF2Studio.Tests/Phase36PngAlphaCrosshairAndFontSizeTests.cs).
- `dotnet build TF2Studio.slnx --no-restore --disable-build-servers -m:1`: **0 advertencias, 0 errores**.
- `dotnet test TF2Studio.slnx --no-build --disable-build-servers -m:1`: **265/265 pruebas superadas** (`0` con error, `0` omitidas).

---

## Fase 41 — Navegación In-Place de Hijos en *Editar en detalle* y Movimiento en Bloque de `TopBar` (`feat/editor-bordes-clientscheme`)

### Cambios realizados

- [x] **Navegación de hijos/hermanos sin cerrar *Editar en detalle...* ([HudDetailNavigationSession.cs](file:///C:/Users/luisi/source/repos/TF2Studio/TF2Studio.HUD/Screens/HudDetailNavigationSession.cs), [ElementDetailViewModel.cs](file:///C:/Users/luisi/source/repos/TF2Studio/TF2Studio.App/ViewModels/ElementDetailViewModel.cs), [ElementDetailWindow.xaml](file:///C:/Users/luisi/source/repos/TF2Studio/TF2Studio.App/Views/ElementDetailWindow.xaml), [HudWorkspaceViewModel.cs](file:///C:/Users/luisi/source/repos/TF2Studio/TF2Studio.App/ViewModels/HudWorkspaceViewModel.cs)):**
  - Extraída la pila de navegación y borradores `HudDetailNavigationSession<TItem, TDraft>` en C# puro dentro de `TF2Studio.HUD` manteniendo abiertos los cambios en progreso al navegar `Padre › Hijo › Hermano`.
  - Añadida barra superior con **← Volver al contenedor**, miga de pan (`BreadcrumbText`) y píldoras de cambio rápido entre hermanos con paleta Blanco y Negro `{DynamicResource}` y UTF-8 con BOM verificado en `ElementDetailWindow.xaml`.
  - Actualización en vivo de vista previa aislada (incluyendo borradores de hijos editados en `ContainerChildItems`), capacidades, propiedades editables y bordes; al pulsar **Aplicar**, se persisten todos los cambios acumulados (hijos y padre) con soporte `Undo/Redo`.
- [x] **Movimiento limpio en bloque de `TopBar` / `FindAGameButton` / `QuitButton` ([MatchmakingTopBarSync.cs](file:///C:/Users/luisi/source/repos/TF2Studio/TF2Studio.HUD/Screens/MatchmakingTopBarSync.cs), [HudScreenParser.cs](file:///C:/Users/luisi/source/repos/TF2Studio/TF2Studio.HUD/Screens/HudScreenParser.cs), [HudWorkspaceViewModel.cs](file:///C:/Users/luisi/source/repos/TF2Studio/TF2Studio.App/ViewModels/HudWorkspaceViewModel.cs)):**
  - Reemplazado el desplazamiento incremental acumulado por recálculo limpio de hijos de `TopBar` desde su posición local VDF (`MoveTopBarAndChildrenInBlock`), eliminando el doble desplazamiento en `SyncChildrenOffsetFromContainer` y preservando `MMDashboard` en `-5` cuando `targetY == 0`.
  - Añadido `ApplyQuitButtonPairBounds` y sincronización bidireccional en vivo/commit/inspector entre `QuitButton`, `FindAGameButton`, `ResumeButton`, `BGPanel`, `PartySlot0..5`, `TopBar` y `MMDashboard`, manteniendo altura compacta coherente (`35 px`) y `FindAGameButton.X = QuitButton.X - FindAGameButton.Width`, con captura pre-arrastre para `Undo/Redo`.

### Verificación

- Añadida suite en [Phase37DetailNavAndTopBarBlockMoveTests.cs](file:///C:/Users/luisi/source/repos/TF2Studio/TF2Studio.Tests/Phase37DetailNavAndTopBarBlockMoveTests.cs) (`3` casos: navegación Padre → Hijo → Hermano → Padre con acumulación de borradores sin cerrar modal, movimientos combinados `FindAGameButton` + `QuitButton` en `matchmakingdashboard.res` sin estiramiento ni desfase tras recarga, y verificación BOM UTF-8 en `ElementDetailWindow.xaml`).
- `dotnet build TF2Studio.Tests\TF2Studio.Tests.csproj --no-restore --disable-build-servers -m:1`: **0 advertencias, 0 errores**.
- `dotnet test TF2Studio.Tests\TF2Studio.Tests.csproj --no-build --disable-build-servers -m:1`: **268/268 pruebas superadas** (`0` con error, `0` omitidas).
- `dotnet build TF2Studio.App\TF2Studio.App.csproj --no-restore --disable-build-servers -m:1 -p:OutDir=obj\verify-out\`: **0 advertencias, 0 errores** (compilación verificada aparte por bloqueo de archivo en `bin\Debug\net10.0-windows\TF2Studio.HUD.dll` mientras `TF2Studio.App.exe` PID `24932` estaba abierto).

---

## Fase 42 — Diagnóstico `PPRR`: Anclajes de Hijos sin Recorte, Integridad VDF y Fuentes Globales (`feat/editor-bordes-clientscheme`)

### Diagnóstico raíz (inspección de `tf/custom/PPRR` y `Documentos/TF2Studio/PPRR` vs `Templates/DefaultTF2/`)

- **Recorte total en `hudplayerhealth.res` y `hudammoweapons.res`:** `HudPlayerHealth` (`0`, `r294`, `241×289`) y `HudWeaponAmmo` (`r491`, `r304`, `491×296`) no son paneles de pantalla completa ni tienen `proportionaltoparent "1"`. En TF2 Source VGUI2, los tokens `c` y `r` sin `proportionaltoparent "1"` se calculan respecto a toda la pantalla (`854×480`) y no respecto al contenedor padre, por lo que `PlayerStatusHealthValue` (`r138`, `r47` -> `716, 433`), `TF2Studio_ImagenPng_1` (`c-23`, `r66` -> `404, 414`), `PlayerStatus_WheelOfDoom` (`c-5`), `PlayerStatus_SpyMarked` (`c29`), `AmmoInClip` (`c76`), `AmmoInReserve` (`c90`, `c89`), `AmmoNoClip` (`c76`) y `TF2Studio_ImagenPng_2` (`r116`, `r66`) quedaban 100 % recortados fuera de sus contenedores en partida mientras el usuario ocultó las imágenes base.
- **Formato/trivia en `VdfNode` (`resource/clientscheme.res`):** Eliminar la primera propiedad de un bloque (`TFFatLineBorder` al perder `"bordertype"`) o agregar bloques/propiedades sobre un bloque recién creado (`"TF2StudioCrosshairFont"\t{\t\t\t"1"`, `"18"` en `CustomFontFiles`) dejaba `{` pegado en la misma línea que la clave hija o con indentación de 1 tabulación.
- **Fuentes globales en `ClientSchemeService.ApplyGlobalSettings`:** Reemplazaba `"name"` en fuentes bitmap (`"bitmap" "1"`, como `"Buttons"`/`"ButtonsSC"`) y dejaba `"OCR A Extended" [$WINDOWS]` en `QuestMap_*` junto a la fuente global elegida.

### Cambios realizados

- [x] **Anclajes seguros por contenedor ([HudAnchorCalculator.cs](file:///C:/Users/luisi/source/repos/TF2Studio/TF2Studio.HUD/Layout/HudAnchorCalculator.cs), [VguiLayoutResolver.cs](file:///C:/Users/luisi/source/repos/TF2Studio/TF2Studio.HUD/Layout/VguiLayoutResolver.cs), [HudVisualElement.cs](file:///C:/Users/luisi/source/repos/TF2Studio/TF2Studio.HUD/Models/HudVisualElement.cs), [HudScreenParser.cs](file:///C:/Users/luisi/source/repos/TF2Studio/TF2Studio.HUD/Screens/HudScreenParser.cs), [HudCanvasItemViewModel.cs](file:///C:/Users/luisi/source/repos/TF2Studio/TF2Studio.App/ViewModels/HudCanvasItemViewModel.cs), [ElementDetailViewModel.cs](file:///C:/Users/luisi/source/repos/TF2Studio/TF2Studio.App/ViewModels/ElementDetailViewModel.cs), [HudWorkspaceViewModel.cs](file:///C:/Users/luisi/source/repos/TF2Studio/TF2Studio.App/ViewModels/HudWorkspaceViewModel.cs)):**
  - Añadidos `HudVisualElement.ProportionalToParent`, `HudAnchorCalculator.CanChildUseRelativeAnchors` y `UsesRelativeVguiToken`: los hijos dentro de contenedores delimitados sin `proportionaltoparent "1"` usan siempre coordenadas enteras locales relativas al contenedor (y se sanean automáticamente al guardar/rebasar si tenían `c`/`r`/`f`/`p` heredados), manteniendo `c`/`r` intactos en contenedores raíz (`HudPlayerHealth`, `HudWeaponAmmo`, `TF2StudioCrosshair`) y en hijos con `proportionaltoparent "1"` (`TopBar`).
- [x] **Preservación de saltos de línea e indentación VDF ([VdfNode.cs](file:///C:/Users/luisi/source/repos/TF2Studio/TF2Studio.HUD/Vdf/VdfNode.cs)):**
  - Corregidos `SetProperty`, `AddBlock` y `RemoveChildrenWhere` (`RemoveProperty`/`RemoveBlock`/`DeduplicateUnconditionalProperty`) para nunca unir `{` con el primer nodo hijo tras inserciones o eliminaciones.
- [x] **Protección de fuentes bitmap y condicionales en `ClientScheme.res` ([ClientSchemeService.cs](file:///C:/Users/luisi/source/repos/TF2Studio/TF2Studio.HUD/Scheme/ClientSchemeService.cs)):**
  - `ApplyGlobalSettings` ahora omite entradas `"bitmap" "1"` y actualiza entradas `"name"` activas en Windows (`[$WINDOWS]`/sin condición) sin corromper condicionales de otras plataformas; `RegisterCustomFontFile` agrega primero el bloque a `CustomFontFiles` antes de escribir sus propiedades para heredar la indentación correcta.

### Verificación

- Añadida prueba integral en [Phase38NewProjectHealthAndVdfIntegrityTests.cs](file:///C:/Users/luisi/source/repos/TF2Studio/TF2Studio.Tests/Phase38NewProjectHealthAndVdfIntegrityTests.cs) simulando creación desde `DefaultTF2`, edición de `ClientScheme.res` + fuente personalizada + crosshair + `hudplayerhealth.res` + `hudammoweapons.res`, instalación en `tf/custom/` y validación estricta de sintaxis/formato VDF, ausencia de BOM UTF-8, preservación de fuentes bitmap y coordenadas locales sin recorte.
- `dotnet build TF2Studio.slnx --no-restore --disable-build-servers -m:1`: **0 advertencias, 0 errores**.
- `dotnet test TF2Studio.slnx --no-build --disable-build-servers -m:1`: **269/269 pruebas superadas** (`0` con error, `0` omitidas).

---

## Fase 43 — Referencia VGUI `DefaultTF2` y Auditoría de Viewmodels Transparentes (`feat/editor-bordes-clientscheme`)

### Cambios y verificaciones realizadas

- [x] **Documento de referencia VGUI ([VGUI_DEFAULTS_REFERENCE.md](file:///C:/Users/luisi/source/repos/TF2Studio/docs/VGUI_DEFAULTS_REFERENCE.md)):**
  - Catalogados controles por `ControlName` (`CExButton`, `CExImageButton`, `Button`, `EditablePanel`, `CExLabel`, `ImagePanel`, `CTFImagePanel`, `ScalableImagePanel`, `ContinuousProgressBar`), matriz de diferencias de botones/tarjetas especiales y reglas de jerarquía Z y contenedores de `hudlayout.res` (incluyendo controles fijados por C++ en `TopBar`).
- [x] **Auditoría de Viewmodels Transparentes (`https://www.tf2hud.com/transparent-viewmodels`):**
  - Verificado que [TransparentViewmodelService.cs](file:///C:/Users/luisi/source/repos/TF2Studio/TF2Studio.HUD/Services/TransparentViewmodelService.cs) (`CreateFlatNormalVtf4x4`) delega en [VtfGenerator.cs](file:///C:/Users/luisi/source/repos/TF2Studio/TF2Studio.HUD/Materials/VtfGenerator.cs) (`CreateVtfFromRgba`) produciendo `tf2studio_refract.vtf` en **`fmt=12` (`BGRA8888`, bytes `[255, 128, 128, maskAlpha]`)** con `DefaultUiFlags = 0x0000230C` (`FlagEightBitAlpha = 0x2000`), `.vmt` con shader `"Refract"` (`$refractamount "0.0"`, `$refracttint "{255 255 255}"`, `$refractblur "0.0"`, `$scale "[1 1]"`, `$normalmap "vgui/replay/thumbnails/tf2studio_refract"`) y bloque `TF2StudioTransparentViewmodel` al final de `scripts/hudlayout.res` (`ControlName "ImagePanel"`, `zpos "-100"`, `wide "f0"`, `tall "480"`, `visible "1"`, `enabled "1"`, `scaleImage "1"`).
  - Verificados los 6 comandos en [Tf2CfgGeneratorService.cs](file:///C:/Users/luisi/source/repos/TF2Studio/TF2Studio.HUD/Services/Tf2CfgGeneratorService.cs) (`mat_motion_blur_enabled "1"`, `mat_motion_blur_strength "0"`, `mat_disable_bloom "1"`, `mat_hdr_level "0"`, `mat_colcorrection_disableentities "1"`, `mat_colorcorrection "0"`).
  - Ampliadas aserciones en [Phase18ProjectExtrasTests.cs](file:///C:/Users/luisi/source/repos/TF2Studio/TF2Studio.Tests/Phase18ProjectExtrasTests.cs) para validar explícitamente `4×4`, `FlagEightBitAlpha` (`0x2000`), `fmt=12` (`BGRA8888`) y todos los atributos de `TF2StudioTransparentViewmodel` en `scripts/hudlayout.res`.

### Verificación

- `dotnet build TF2Studio.slnx --no-restore --disable-build-servers -m:1`: **0 advertencias, 0 errores**.
- `dotnet test TF2Studio.slnx --no-build --disable-build-servers -m:1`: **269/269 pruebas superadas** (`0` con error, `0` omitidas).

---

## Fase 44 — Editor Visual de Animaciones de Estado del HUD (`feat/animaciones-estado-hud`)

### Cambios realizados

- [x] **Modelo y configuración persistente ([ProjectExtrasConfig.cs](file:///C:/Users/luisi/source/repos/TF2Studio/TF2Studio.Core/Entities/ProjectExtrasConfig.cs)):**
  - Añadidos `HudAnimationInterpolation` (`Linear`, `Accel`, `Deaccel`), `HudAnimationStateKind` (`LowHealth`, `Overheal`, `LowAmmo`, `MedicCharged`), `HudAnimationStateSettings` y `HudAnimationsSettings` dentro de `ProjectExtrasConfig` con valores predeterminados fieles a TF2 y clonación segura en `Clone()`.
- [x] **Servicio lossless de animaciones y manifest ([HudAnimationsService.cs](file:///C:/Users/luisi/source/repos/TF2Studio/TF2Studio.HUD/Services/HudAnimationsService.cs)):**
  - Genera y actualiza `scripts/hudanimations_custom.txt` (en UTF-8 sin BOM) para los 4 pares de eventos principales (`HudHealthDyingPulse`/`*Loop`/`*Stop`, `HudHealthBonusPulse`/`*Loop`/`*Stop`, `HudLowAmmoPulse`/`*Loop`/`*Stop` y `HudMedicCharged`/`*Loop`/`*Stop`) animando únicamente propiedades soportadas por cada `ControlName` en TF2 (`PlayerStatusHealthBonusImage` `Alpha` + `PlayerStatusHealthValue` `FgColor`; `HudWeaponLowAmmoImage` `Alpha` + `AmmoInClip`/`AmmoInReserve`/`AmmoNoClip` `FgColor`; `ChargeLabel`, `IndividualChargesLabel` y `ChargeMeter` `FgColor`) sin emitir `FgColor` sobre `ImagePanel`, sin modificar `scripts/hudanimations_tf.txt` ni depender de `BgColor` en controles con `paintbackground "0"`.
  - Añadido `LoadDefaultsFromTemplate` para leer directamente `Templates/DefaultTF2/scripts/hudanimations_tf.txt` y `Templates/DefaultTF2/resource/clientscheme.res` (`TanDark`, `TanLight`, `TanDarker` y tiempos `0.25s` / `0.40s` / `0.25s` / `0.60s`), manteniendo compatibilidad con colores y rutas originales al restaurar.
  - Registra `"file" "scripts/hudanimations_custom.txt"` en `scripts/hudanimations_manifest.txt` estrictamente antes de `"scripts/hudanimations_tf.txt"` sin duplicados y preservando comentarios y entradas previas de terceros; cuando los 4 estados se desactivan y no quedan bloques ajenos, limpia el archivo personalizado y retira su entrada del manifest.
  - Parsea `scripts/hudanimations_custom.txt` existente al abrir el proyecto ([HudWorkspaceViewModel.cs](file:///C:/Users/luisi/source/repos/TF2Studio/TF2Studio.App/ViewModels/HudWorkspaceViewModel.cs)) y al abrir el modal ([ProjectExtrasViewModel.cs](file:///C:/Users/luisi/source/repos/TF2Studio/TF2Studio.App/ViewModels/ProjectExtrasViewModel.cs)), preservando cualquier evento personalizado ajeno o comentario previo y resolviendo colores RGBA/claves de `ClientScheme.res` (incluida prioridad del color base `*Stop`).
- [x] **Pestaña **Animaciones** con vista previa fiel al juego *(deshabilitada temporalmente para revisión posterior)* ([ProjectExtrasViewModel.cs](file:///C:/Users/luisi/source/repos/TF2Studio/TF2Studio.App/ViewModels/ProjectExtrasViewModel.cs), [ProjectExtrasWindow.xaml](file:///C:/Users/luisi/source/repos/TF2Studio/TF2Studio.App/Views/ProjectExtrasWindow.xaml), [App.xaml.cs](file:///C:/Users/luisi/source/repos/TF2Studio/TF2Studio.App/App.xaml.cs), [MainViewModel.cs](file:///C:/Users/luisi/source/repos/TF2Studio/TF2Studio.App/ViewModels/MainViewModel.cs), [WpfDialogService.cs](file:///C:/Users/luisi/source/repos/TF2Studio/TF2Studio.App/Services/WpfDialogService.cs)):**
  - Añadida la pestaña **Animaciones** en paleta Blanco y Negro (`{DynamicResource}`) con selector de los 4 estados, toggle de activación, colores RGBA de 4 componentes y selector rápido de colores de `ClientScheme.res`, color `BgColor` opcional, duración de ciclo, curva `Linear`/`Accel`/`Deaccel`, rango `Alpha` (`0–255`), restauración individual/global desde `Templates/DefaultTF2`, simulación `*Stop` y vista del script generado; **dejada temporalmente deshabilitada (`IsEnabled="False"`, `Opacity="0.45"`, `· Próximamente` y resguardo en `NormalizeAllowedTabIndex` / `OnSelectedTabIndexChanged` para evitar su selección al abrir `Extras del proyecto`)** mientras se retoma en una revisión posterior, manteniendo intactos [HudAnimationsService.cs](file:///C:/Users/luisi/source/repos/TF2Studio/TF2Studio.HUD/Services/HudAnimationsService.cs), el ViewModel, [Phase39HudAnimationsTests.cs](file:///C:/Users/luisi/source/repos/TF2Studio/TF2Studio.Tests/Phase39HudAnimationsTests.cs) y asegurando que proyectos nuevos no generen `scripts/hudanimations_custom.txt`.
  - Corregido el temporizador de la vista previa (`DispatcherPriority.Normal` + reanudación al cambiar a la pestaña `Animaciones`) para animar en tiempo real tanto en modo `Original TF2` como en modo personalizado salvo pausa o simulación `*Stop`, con tarjetas fieles a TF2: cruz de salud (`PlayerStatusHealthImage`/`BG`/`BonusImage`) + número (`25`/`260`), placa de munición (`2 / 12` con `HudWeaponLowAmmoImage`) y medidor Medic (`ÜBERCHARGE 100%` + `ChargeMeter`).
  - Ajustado `OpenProjectCfgPreviewAsync` en `HudWorkspaceViewModel.cs` al nuevo índice `6` de **Resumen CFG** y limpieza automática del temporizador al cerrar el diálogo.

### Verificación

- Verificado **UTF-8 con BOM (`BOM: EF BB BF`)** en [ProjectExtrasWindow.xaml](file:///C:/Users/luisi/source/repos/TF2Studio/TF2Studio.App/Views/ProjectExtrasWindow.xaml).
- Añadida y actualizada suite en [Phase39HudAnimationsTests.cs](file:///C:/Users/luisi/source/repos/TF2Studio/TF2Studio.Tests/Phase39HudAnimationsTests.cs) (`11` casos: paridad directa con `Templates/DefaultTF2/scripts/hudanimations_tf.txt` + `clientscheme.res`, orden en `hudanimations_manifest.txt` sin duplicados ni líneas fusionadas —reparando archivos fusionados como el detectado en `tf/custom/dada`—, intocabilidad de `hudanimations_tf.txt`, serialización/carga *round-trip* de los 4 pares de eventos y controles exactos sin `Alpha` destructivo en dígitos, `Alpha` instantáneo estable (`Linear 0.0 0.0`) cuando `MinAlpha == MaxAlpha == 255`, limpieza explícita de `AnimateBgColor` y `0 0 0 0` en `CreateSuggestedVisible`, actualización de `fgcolor` en `PlayerStatusHealthValue` sin inyectar `fgcolor_override` conflictivo, preservación lossless de eventos manuales de terceros, limpieza al desactivar, inclusión en `ExportHudAsync` e `InstallToCustomAsync` y persistencia JSON + `Clone()`).
- Correcciones adicionales tras inspección de `Documents/TF2Studio/dada` y `tf/custom/dada`: reparada la concatenación en una sola línea en `HudAnimationsService.BuildUpdatedManifestContent`, activación automática de `Enabled = true` al editar propiedades en `HudAnimationStateCardViewModel`, eliminación de `FgColor` sobre `ImagePanel` (`PlayerStatusHealthBonusImage` / `HudWeaponLowAmmoImage`), inclusión de `AmmoInReserve` en `HudLowAmmoPulse`, conservación de `"fgcolor"` sin `"fgcolor_override"` nuevo en [HudScreenParser.cs](file:///C:/Users/luisi/source/repos/TF2Studio/TF2Studio.HUD/Screens/HudScreenParser.cs), emisión de `Alpha` instantáneo (`0.0 0.0`) en [HudAnimationsService.cs](file:///C:/Users/luisi/source/repos/TF2Studio/TF2Studio.HUD/Services/HudAnimationsService.cs) cuando `MinAlpha == MaxAlpha` (y sin pulso de opacidad/escala en la vista previa cuando `MinAlpha == MaxAlpha`), desactivación de `AnimateBgColor = false` + `"0 0 0 0"` en **Pulso visible** (`HudAnimationStateSettings.CreateSuggestedVisible`) y al restaurar original de TF2, y aislamiento de `AnimationPreviewBgBrush` detrás de la caja del número en [ProjectExtrasWindow.xaml](file:///C:/Users/luisi/source/repos/TF2Studio/TF2Studio.App/Views/ProjectExtrasWindow.xaml).
- `dotnet build TF2Studio.slnx --no-restore --disable-build-servers -m:1`: **0 advertencias, 0 errores**.
- `dotnet test TF2Studio.slnx --no-build --disable-build-servers -m:1`: **280/280 pruebas superadas** (`0` con error, `0` omitidas).

---

## Fase 45 — Soporte completo de Scoreboard (`scoreboard.res`) y Retrato de clase 3D/2D (`feat/scoreboard-y-retrato-clase`)

### Cambios realizados

- [x] **Parseo lossless y vista previa realista de `resource/ui/scoreboard.res` ([HudScreenParser.cs](file:///C:/Users/luisi/source/repos/TF2Studio/TF2Studio.HUD/Screens/HudScreenParser.cs), [HudControlCapabilities.cs](file:///C:/Users/luisi/source/repos/TF2Studio/TF2Studio.HUD/Models/HudControlCapabilities.cs), [HudControlDisplayNames.cs](file:///C:/Users/luisi/source/repos/TF2Studio/TF2Studio.HUD/Screens/HudControlDisplayNames.cs), [HudPreviewVisibilityPolicy.cs](file:///C:/Users/luisi/source/repos/TF2Studio/TF2Studio.HUD/Screens/HudPreviewVisibilityPolicy.cs), [Tf2LocalizationService.cs](file:///C:/Users/luisi/source/repos/TF2Studio/TF2Studio.HUD/Localization/Tf2LocalizationService.cs)):**
  - Verificado [HudScreenCatalog.cs](file:///C:/Users/luisi/source/repos/TF2Studio/TF2Studio.HUD/Screens/HudScreenCatalog.cs) con `scoreboard` (`resource/ui/scoreboard.res`) en `En partida` y ampliados los nombres amigables en español para cabeceras, listas, contadores, líneas divisoras y estadísticas locales (`BlueTeamLabel`, `RedTeamLabel`, `BlueTeamScore`, `RedTeamScore`, `ServerLabel`, `MapName`, `MainBG`, `ShadedBar`, `LocalPlayerStatsPanel`, `LocalPlayerDuelStatsPanel`).
  - Añadido renderizado de filas realistas en `PopulateScoreboardListPreviewSubElements` para `BluePlayerList` / `RedPlayerList` (`SectionedListPanel`) con cabecera de equipo, columnas de puntuación y ping, respeto de `linespacing`/`linegap`, colores y fuente personalizados al vuelo ([HudWorkspaceViewModel.cs](file:///C:/Users/luisi/source/repos/TF2Studio/TF2Studio.App/ViewModels/HudWorkspaceViewModel.cs), [ElementDetailViewModel.cs](file:///C:/Users/luisi/source/repos/TF2Studio/TF2Studio.App/ViewModels/ElementDetailViewModel.cs)).
  - Añadidas variables/tokens de respaldo en [Tf2LocalizationService.cs](file:///C:/Users/luisi/source/repos/TF2Studio/TF2Studio.HUD/Localization/Tf2LocalizationService.cs) (`%kills%`, `%deaths%`, `%damage%`, `#TF_ScoreBoard_*`, `#Scoreboard_TimeLeftLabel`, etc.) para previsualizar `LocalPlayerStatsPanel` con datos legibles, corregido el `fillcolor` en `SyncElementToVdf` para `ShadedBar` / `ImagePanel` sin `bgcolor_override`, ajustadas capacidades de `SectionedListPanel` y ordenado `ZPos` / fondo transparente en `scores` y contenedores padre ([HudCanvasItemViewModel.cs](file:///C:/Users/luisi/source/repos/TF2Studio/TF2Studio.App/ViewModels/HudCanvasItemViewModel.cs)) sin perder bloques `if_mvm` ni subclaves de `SectionedListPanel`.
- [x] **Selector de Retrato 3D vs 2D (`cl_hud_playerclass_use_playermodel`) y `resource/ui/hudplayerclass.res` ([ProjectExtrasConfig.cs](file:///C:/Users/luisi/source/repos/TF2Studio/TF2Studio.Core/Entities/ProjectExtrasConfig.cs), [Tf2CfgGeneratorService.cs](file:///C:/Users/luisi/source/repos/TF2Studio/TF2Studio.HUD/Services/Tf2CfgGeneratorService.cs), [ProjectExtrasViewModel.cs](file:///C:/Users/luisi/source/repos/TF2Studio/TF2Studio.App/ViewModels/ProjectExtrasViewModel.cs), [ProjectExtrasWindow.xaml](file:///C:/Users/luisi/source/repos/TF2Studio/TF2Studio.App/Views/ProjectExtrasWindow.xaml), [HudScreenCatalog.cs](file:///C:/Users/luisi/source/repos/TF2Studio/TF2Studio.HUD/Screens/HudScreenCatalog.cs)):**
  - Añadida la propiedad `ViewmodelExtrasSettings.UsePlayerModelPortrait` (por defecto `true`) y emisión de `cl_hud_playerclass_use_playermodel "1"` / `"0"` en `cfg/tf2studio_base.cfg` y en **Resumen CFG** al guardar, exportar o instalar en `tf/custom/`.
  - Añadido el selector **Retrato de clase en HUD** (`Modelo 3D en vivo (1)` / `Imagen 2D clásica (0)`) en la pestaña **Viewmodels y Visual** manteniendo paleta Blanco y Negro (`{DynamicResource}`).
  - Añadida la pantalla `player_class` (`Retrato de clase`, `resource/ui/hudplayerclass.res`) al catálogo `En partida`, registrado `HudPlayerClass` en `SiblingParentContainerNames` (`DefaultContainerBounds`: `"0", "0", "f0", "480"`) para evitar tokens `c`/`r` fuera de contenedor cuando el padre está acotado sin `"proportionaltoparent" "1"`, preservando `model`/`customclassdata`/`[$X360]`, y añadida vista previa `3D` para `CTFPlayerModelPanel` (`classmodelpanel`) sin tapar `PlayerStatusClassImage`.

### Verificación

- Verificado **UTF-8 con BOM** en [ProjectExtrasWindow.xaml](file:///C:/Users/luisi/source/repos/TF2Studio/TF2Studio.App/Views/ProjectExtrasWindow.xaml).
- Añadidas `4` pruebas unitarias en [Phase40ScoreboardAndPlayerClassTests.cs](file:///C:/Users/luisi/source/repos/TF2Studio/TF2Studio.Tests/Phase40ScoreboardAndPlayerClassTests.cs) (`Catalog_IncludesScoreboardAndPlayerClassInGameScreens`, `Scoreboard_ParsesMockPlayerLists_Localization_AndSavesLosslessPreservingIfMvm`, `CfgGenerator_EmitsUsePlayerModelPortrait_OnPreviewSaveAndClone`, `HudPlayerClass_Parses2DAnd3DPanel_PreservesCustomClassData_AndWritesLocalCoordsWhenBoundedWithoutProportional`).
- `dotnet build TF2Studio.slnx --no-restore --disable-build-servers -m:1`: **0 advertencias, 0 errores**.
- `dotnet test TF2Studio.slnx --no-build --disable-build-servers -m:1`: **283/283 pruebas superadas** (`0` con error, `0` omitidas).

---

## Fase 46 — Escala real de imágenes (`SubImage` y `scaleImage`) + Ajuste de imagen

### Cambios realizados

- [x] **Cálculo de ajuste de imagen sin dependencias externas ([HudImageFitCalculator.cs](file:///C:/Users/luisi/source/repos/TF2Studio/TF2Studio.HUD/Layout/HudImageFitCalculator.cs)):**
  - Añadido `HudImageFitMode` (`FillContainer`, `FitAspectCentered`, `OriginalUnscaled`), lectura directa de dimensiones naturales PNG (`IHDR`) y `.vtf` desde disco (con fallback a `Tf2TextureCacheService.TryGetTextureDimensions` para texturas resueltas desde VPK), `ApplyImageFit`, `InferFitMode` y `SyncSubImageWithParentButtonResize`.
- [x] **Capacidades y persistencia lossless de `SubImage` y `scaleImage` ([HudVisualElement.cs](file:///C:/Users/luisi/source/repos/TF2Studio/TF2Studio.HUD/Models/HudVisualElement.cs), [HudControlCapabilities.cs](file:///C:/Users/luisi/source/repos/TF2Studio/TF2Studio.HUD/Models/HudControlCapabilities.cs), [HudScreenParser.cs](file:///C:/Users/luisi/source/repos/TF2Studio/TF2Studio.HUD/Screens/HudScreenParser.cs)):**
  - Habilitado `SupportsImage` en `CExImageButton` con `SubImage` o propiedades `image_default`/`image_armed` (`scout`, `soldier`, etc. en `classselection.res`).
  - Añadido `ScaleImageModifiedByUser` para respetar tanto `"scaleImage" "1"` como `"scaleImage" "0"` al guardar `.res`, sincronizar `image_default` / `image_armed` y `scaleImage` en botones `CExImageButton` (`SyncImageButtonStateProperties`), dimensionar `SubImage` al tamaño del botón padre en `MaterializeChildSubBlock` y superponer en memoria los cambios de `NestedChildren` sobre `SubElements` (`OverlayModifiedNestedChildrenOnSubElements`).
- [x] **Lienzo WPF, caché de dimensiones y selector **Ajuste de imagen** ([Tf2TextureCacheService.cs](file:///C:/Users/luisi/source/repos/TF2Studio/TF2Studio.App/Services/Tf2TextureCacheService.cs), [HudCanvasItemViewModel.cs](file:///C:/Users/luisi/source/repos/TF2Studio/TF2Studio.App/ViewModels/HudCanvasItemViewModel.cs), [HudWorkspaceViewModel.cs](file:///C:/Users/luisi/source/repos/TF2Studio/TF2Studio.App/ViewModels/HudWorkspaceViewModel.cs), [ElementDetailViewModel.cs](file:///C:/Users/luisi/source/repos/TF2Studio/TF2Studio.App/ViewModels/ElementDetailViewModel.cs), [HudWorkspaceView.xaml](file:///C:/Users/luisi/source/repos/TF2Studio/TF2Studio.App/Views/HudWorkspaceView.xaml), [ElementDetailWindow.xaml](file:///C:/Users/luisi/source/repos/TF2Studio/TF2Studio.App/Views/ElementDetailWindow.xaml)):**
  - Renderizado con `Stretch.Fill` cuando `ScaleImage` es `true` y `Stretch.None` dentro de contenedores con `ClipToBounds="True"` cuando es `false` (`scaleImage "0"`), evitando doble renderizado sobre el botón padre cuando existe `SubImage` activo.
  - Añadido el selector **Ajuste de imagen** (`Llenar contenedor (Estirar)`, `Ajustar manteniendo proporción (Centrado)` y `Tamaño original (Sin estirar)`) en el Inspector derecho y en *Editar en detalle...* (`ElementDetailWindow`), activando `scaleImage "1"` y ajustando `SubImage` automáticamente al asignar una nueva imagen o redimensionar un `CExImageButton`.

- [x] **Soporte completo de Botón de acción TF2 (`mainmenuoverride.res`), `SubImage` y `SubButton`:**
  - Añadido `HudImageFitCalculator.IsImageCapableButton` para tratar uniformemente `CExImageButton`, `HudElementKind.ActionButton` y botones con `SubImage`/`image`, habilitando `SupportsImage` y `SupportsButtonImageColors` en `HudControlCapabilities` y sincronizando también hijos `SubButton` + `SubImage` al redimensionar.
  - En `HudScreenParser.SyncElementToVdf`, al asignar imagen o `SubImage` a un **Botón de acción TF2**, se promociona automáticamente su `"ControlName"` a `"CExImageButton"` (manteniendo `"CExButton"` cuando no tiene imagen) y se crea/actualiza `"SubImage"` (`xpos "0"`, `ypos "0"`, `wide`/`tall` sincronizados, `scaleImage "1"`).
  - En `HudWorkspaceViewModel`, `ElementDetailViewModel`, `HudWorkspaceView.xaml` y `ElementDetailWindow.xaml`, habilitada la creación automática de `SubImage` al asignar/importar PNG también desde *Editar en detalle...*, reajuste en vivo de `SubImage` al redimensionar y orden correcto del fondo respecto a `HasResolvedImage`.

### Verificación

- Verificado **UTF-8 con BOM (`BOM: EF BB BF`)** en [HudWorkspaceView.xaml](file:///C:/Users/luisi/source/repos/TF2Studio/TF2Studio.App/Views/HudWorkspaceView.xaml) y [ElementDetailWindow.xaml](file:///C:/Users/luisi/source/repos/TF2Studio/TF2Studio.App/Views/ElementDetailWindow.xaml).
- Añadida suite en [Phase42ImageScalingAndSubImageTests.cs](file:///C:/Users/luisi/source/repos/TF2Studio/TF2Studio.Tests/Phase42ImageScalingAndSubImageTests.cs) (`4` casos: ajuste **Llenar contenedor**, **Proporción centrada** con redimensionado automático y **Tamaño original** con `"scaleImage" "0"` lossless sobre `scout` en `classselection.res`; ajuste proporcional y `scaleImage "0"` en `ImagePanel`; superposición en memoria de `SubImage` sobre `SubElements`; y creación de **Botón de acción TF2** nuevo en `mainmenuoverride.res` con asignación de imagen, redimensionado a mayor ancho y llenado 100% con `"ControlName" "CExImageButton"` y `"scaleImage" "1"`).
- `dotnet build TF2Studio.slnx --no-restore --disable-build-servers -m:1`: **0 advertencias, 0 errores**.
- `dotnet test TF2Studio.slnx --no-build --disable-build-servers -m:1`: **287/287 pruebas superadas** (`0` con error, `0` omitidas).

---

## Fase 47 — Edición directa de hijos en lienzo, contornos fantasma del Menú y desbloqueo de Matchmaking

### Cambios realizados

- [x] **Arrastre/redimensionado en lienzo y coordenadas locales de hijos anidados ([HudWorkspaceView.xaml](file:///C:/Users/luisi/source/repos/TF2Studio/TF2Studio.App/Views/HudWorkspaceView.xaml), [HudWorkspaceViewModel.cs](file:///C:/Users/luisi/source/repos/TF2Studio/TF2Studio.App/ViewModels/HudWorkspaceViewModel.cs), [HudCanvasItemViewModel.cs](file:///C:/Users/luisi/source/repos/TF2Studio/TF2Studio.App/ViewModels/HudCanvasItemViewModel.cs), [ElementDetailViewModel.cs](file:///C:/Users/luisi/source/repos/TF2Studio/TF2Studio.App/ViewModels/ElementDetailViewModel.cs), [HudVisualElement.cs](file:///C:/Users/luisi/source/repos/TF2Studio/TF2Studio.HUD/Models/HudVisualElement.cs), [HudScreenParser.cs](file:///C:/Users/luisi/source/repos/TF2Studio/TF2Studio.HUD/Screens/HudScreenParser.cs)):**
  - Añadidas manijas interactivas (`Thumb` de movimiento y redimensionado con `HitboxInteractionBehavior`) en el overlay superior para el hijo seleccionado (`IsSelectedNestedChildMovable`), evitando que el botón padre robe el foco o arrastre al intentar mover el `Ícono` / `SubImage`.
  - Actualización en vivo de `HudSubElementRenderItem` al arrastrar hijos (`UpdateLiveNestedSubElementPreview`), invocación de `RefreshNestedAncestorPreview` en `CommitTransform`, y recursividad en `OverlayModifiedNestedChildrenOnSubElements` (usando `HasOwnVisualEdits`) para reflejar hijos de nivel 2+ (`ReplayBrowserButton > SubButton > SubImage`, `VRModeButton > SubButton > SubImage`).
  - Conversión explícita entre coordenadas **locales al contenedor padre** (`ToInspectorX`/`Y`, `FromInspectorX`/`Y`, etiquetas `Posición X (local)` / `Posición Y (local)`) y coordenadas globales del lienzo en el Inspector y en `ElementDetailViewModel`, evitando saltos a `x = 0` al editar o aplicar `Ajuste de imagen`.
- [x] **Contornos fantasma de `mainmenuoverride.res` en `matchmakingdashboard.res` ([HudOverlayGeometry.cs](file:///C:/Users/luisi/source/repos/TF2Studio/TF2Studio.HUD/Screens/HudOverlayGeometry.cs), [HudWorkspaceViewModel.cs](file:///C:/Users/luisi/source/repos/TF2Studio/TF2Studio.App/ViewModels/HudWorkspaceViewModel.cs), [HudWorkspaceView.xaml](file:///C:/Users/luisi/source/repos/TF2Studio/TF2Studio.App/Views/HudWorkspaceView.xaml)):**
  - Añadido `HudMainMenuGhostOutline` y `BuildMainMenuGhostOutlines` (filtrando `Background` y raíces a pantalla completa) más el toggle discreto **Ver contornos del Menú** (`ShowMainMenuGhostOutlines`) sobre el lienzo al editar `Selector de modo`, dibujando guías no interactivas (`IsHitTestVisible="False"`).
- [x] **Desbloqueo de `QueueContainer`, `PartySlot0..5`, `DisconnectButton` y `ResumeButton` ([HudScreenParser.cs](file:///C:/Users/luisi/source/repos/TF2Studio/TF2Studio.HUD/Screens/HudScreenParser.cs), [MatchmakingTopBarSync.cs](file:///C:/Users/luisi/source/repos/TF2Studio/TF2Studio.HUD/Screens/MatchmakingTopBarSync.cs), [Phase17LockHideAndTopBarTests.cs](file:///C:/Users/luisi/source/repos/TF2Studio/TF2Studio.Tests/Phase17LockHideAndTopBarTests.cs)):**
  - Liberados para mover/redimensionar en lienzo e Inspector manteniendo sincronización en bloque con `TopBar` y `MMDashboard`, actualización de overrides `[!$POSIX]` en dimensiones modificadas, y avisos informativos discretos en `MatchmakingTopBarSync.GetSyncNotice`.

---

## Fase 48 — Entrada numérica sin saltos, confirmación con `Enter` y variantes de tamaño por elemento en `ClientScheme.res`

### Cambios realizados

- [x] **Escritura fluida de tamaños de fuente (2+ dígitos) y compromiso en vivo / `Enter` ([TextBoxInputCommitBehavior.cs](file:///C:/Users/luisi/source/repos/TF2Studio/TF2Studio.App/Behaviors/TextBoxInputCommitBehavior.cs), [CustomFontSelectorState.cs](file:///C:/Users/luisi/source/repos/TF2Studio/TF2Studio.HUD/Scheme/CustomFontSelectorState.cs), [ClientSchemeEditorViewModel.cs](file:///C:/Users/luisi/source/repos/TF2Studio/TF2Studio.App/ViewModels/ClientSchemeEditorViewModel.cs), [CustomFontSectionControl.xaml](file:///C:/Users/luisi/source/repos/TF2Studio/TF2Studio.App/Controls/CustomFontSectionControl.xaml), [ClientSchemeEditorWindow.xaml](file:///C:/Users/luisi/source/repos/TF2Studio/TF2Studio.App/Views/ClientSchemeEditorWindow.xaml), [HudWorkspaceView.xaml](file:///C:/Users/luisi/source/repos/TF2Studio/TF2Studio.App/Views/HudWorkspaceView.xaml), [ElementDetailWindow.xaml](file:///C:/Users/luisi/source/repos/TF2Studio/TF2Studio.App/Views/ElementDetailWindow.xaml)):**
  - Creado el behavior reutilizable `TextBoxInputCommitBehavior` (MVVM estricto, 0 lógica en code-behind) que actualiza el lienzo en vivo al escribir números válidos (respetando `-`, `.` y valores iniciales menores a `MinLiveValue`) y confirma/normaliza al pulsar `Enter` o perder el foco en `Ancho`, `Alto`, `Posición X/Y` y `Offset X/Y`.
  - Añadidos `CustomFontSizeText` / `CommitCustomFontSizeText` (`CustomFontSelectorState`) y `TallText` / `CommitTallText` (`SchemeFontItemViewModel`) para escribir `12`, `24`, `48`, etc. sin que el dígito inicial `1` salte prematuramente al mínimo `6`.
- [x] **Variantes dedicadas por elemento y preservación de tamaños con fuente global ([ClientSchemeService.cs](file:///C:/Users/luisi/source/repos/TF2Studio/TF2Studio.HUD/Scheme/ClientSchemeService.cs), [CustomFontSelectorState.cs](file:///C:/Users/luisi/source/repos/TF2Studio/TF2Studio.HUD/Scheme/CustomFontSelectorState.cs)):**
  - Añadido `ClientSchemeService.EnsureFontSizeVariant` para clonar/reutilizar entradas dedicadas `<BaseFont>_<Size>` (conservando familia, `weight`, `antialias` y `dropshadow`) cuando se cambia el tamaño desde el Inspector o `Editar en detalle...`, visible siempre junto a `Tipo de fuente` sin alterar otros controles que compartan la fuente base.
  - Verificado que `ApplyGlobalSettings` actualice únicamente la familia (`name`) respetando cada `tall` individual.

### Verificación

- Verificado **UTF-8 con BOM (`0xEF 0xBB 0xBF`)** en [HudWorkspaceView.xaml](file:///C:/Users/luisi/source/repos/TF2Studio/TF2Studio.App/Views/HudWorkspaceView.xaml), [ElementDetailWindow.xaml](file:///C:/Users/luisi/source/repos/TF2Studio/TF2Studio.App/Views/ElementDetailWindow.xaml), [ClientSchemeEditorWindow.xaml](file:///C:/Users/luisi/source/repos/TF2Studio/TF2Studio.App/Views/ClientSchemeEditorWindow.xaml) y [CustomFontSectionControl.xaml](file:///C:/Users/luisi/source/repos/TF2Studio/TF2Studio.App/Controls/CustomFontSectionControl.xaml).
- Añadidas suites [Phase43NestedDragAndMatchmakingGuidesTests.cs](file:///C:/Users/luisi/source/repos/TF2Studio/TF2Studio.Tests/Phase43NestedDragAndMatchmakingGuidesTests.cs) (`3` casos) y [Phase44InspectorInputAndFontSizingTests.cs](file:///C:/Users/luisi/source/repos/TF2Studio/TF2Studio.Tests/Phase44InspectorInputAndFontSizingTests.cs) (`2` casos).
- `dotnet build TF2Studio.slnx --no-restore --disable-build-servers -m:1`: **0 advertencias, 0 errores**.
- `dotnet test TF2Studio.slnx --no-build --disable-build-servers -m:1`: **292/292 pruebas superadas** (`0` con error, `0` omitidas).

---

## Fase 49 — Diagnóstico de menú, clamping padre-hijo, lenguaje natural al 100 % y pantallas de Equipamiento/Estadísticas/Inventario

### Cambios realizados

- [x] **Diagnóstico y corrección de causa raíz en menú principal y buscador de partidas (`PruebaFinal` / TF2):**
  - Detectado en `C:\Program Files (x86)\Steam\steamapps\common\Team Fortress 2\tf\custom\PruebaFinal\`:
    1. En `resource/ui/mainmenuoverride.res`, `Background` conservaba `"visible" "0"` (valor de fábrica) y overrides estacionales (`if_christmas_1` -> `../console/background_xmas2023_widescreen`) al asignar una imagen personalizada directamente en el lienzo, además de no haberse aplicado `materials/console/` desde `Extras del proyecto`.
    2. En `resource/ui/matchmakingdashboard.res`, el contenedor padre `TopBar` había quedado marcado con `"tf2studio_hidden" "1"`, `"xpos" "9999"`, `"wide" "0"`, `"tall" "0"`, `"visible" "0"`, ocultando en TF2 todos sus hijos (`FindAGameButton`, `QuitButton`, `PartySlot0..5`).
  - Corregido en [HudScreenParser.cs](file:///C:/Users/luisi/source/repos/TF2Studio/TF2Studio.HUD/Screens/HudScreenParser.cs), [HudWorkspaceViewModel.cs](file:///C:/Users/luisi/source/repos/TF2Studio/TF2Studio.App/ViewModels/HudWorkspaceViewModel.cs) y [ElementDetailViewModel.cs](file:///C:/Users/luisi/source/repos/TF2Studio/TF2Studio.App/ViewModels/ElementDetailViewModel.cs): asignar imagen a `Background` activa automáticamente `visible "1"` / `enabled "1"` y sincroniza los bloques estacionales (`if_halloween_*`, `if_christmas_*`, `if_fullmoon`); se prohíbe ocultar contenedores estructurales como `TopBar` (y se autorreparan si llegan ocultos de proyectos previos) y se preservan `materials/console/*`, `mainmenuoverride.res` y `matchmakingdashboard.res` en exportación diferencial.
- [x] **Límite estricto de hijos dentro del contenedor padre ([HudChildBoundaryClamp.cs](file:///C:/Users/luisi/source/repos/TF2Studio/TF2Studio.HUD/Layout/HudChildBoundaryClamp.cs), [HitboxInteractionBehavior.cs](file:///C:/Users/luisi/source/repos/TF2Studio/TF2Studio.App/Behaviors/HitboxInteractionBehavior.cs), [HudCanvasItemViewModel.cs](file:///C:/Users/luisi/source/repos/TF2Studio/TF2Studio.App/ViewModels/HudCanvasItemViewModel.cs), [HudWorkspaceViewModel.cs](file:///C:/Users/luisi/source/repos/TF2Studio/TF2Studio.App/ViewModels/HudWorkspaceViewModel.cs), [ElementDetailViewModel.cs](file:///C:/Users/luisi/source/repos/TF2Studio/TF2Studio.App/ViewModels/ElementDetailViewModel.cs)):**
  - Al arrastrar, usar guías magnéticas, mover con teclado (`Nudge`) o editar `X`/`Y`/`Ancho`/`Alto` desde el lienzo, Inspector o `ElementDetailWindow`, cualquier hijo anidado queda acotado dentro de `[0..ParentWidth, 0..ParentHeight]` a menos que el padre crezca primero.
- [x] **Lenguaje natural al 100 % sin identificadores técnicos crudos ([HudControlDisplayNames.cs](file:///C:/Users/luisi/source/repos/TF2Studio/TF2Studio.HUD/Screens/HudControlDisplayNames.cs), [HudWorkspaceView.xaml](file:///C:/Users/luisi/source/repos/TF2Studio/TF2Studio.App/Views/HudWorkspaceView.xaml), [ElementDetailWindow.xaml](file:///C:/Users/luisi/source/repos/TF2Studio/TF2Studio.App/Views/ElementDetailWindow.xaml), [HudOverlayGeometry.cs](file:///C:/Users/luisi/source/repos/TF2Studio/TF2Studio.HUD/Screens/HudOverlayGeometry.cs)):**
  - Mapeados en español natural todos los controles de Equipamiento, Estadísticas, Inventario, fondos (`Fondo superior`, `Fondo inferior`, `Fondo del inventario`), `Notifications_ShowButtonPanel_SB` (`Botón de notificaciones`), `LoadoutPresetPanel` (`Equipamientos (A, B, C, D)`) y elementos creados (`TF2Studio_*`), con inferencia por rol/texto/imagen para no exponer identificadores crudos en Capas, Inspector, breadcrumbs ni `ElementDetailWindow`.
- [x] **Equipamiento, Estadísticas, Inventario y fondos protegidos ([HudScreenCatalog.cs](file:///C:/Users/luisi/source/repos/TF2Studio/TF2Studio.HUD/Screens/HudScreenCatalog.cs), [HudPreviewVisibilityPolicy.cs](file:///C:/Users/luisi/source/repos/TF2Studio/TF2Studio.HUD/Screens/HudPreviewVisibilityPolicy.cs), [Tf2LocalizationService.cs](file:///C:/Users/luisi/source/repos/TF2Studio/TF2Studio.HUD/Localization/Tf2LocalizationService.cs)):**
  - Añadidas pantallas `Menú de Inventario` (`charinfoloadoutsubpanel.res`, cargando miniaturas `activeimage` de `Imagen de Scout`..`Imagen de Spy`), `Marco Inventario y Estadísticas` (`charinfopanel.res`) y `Estadísticas (Perfil)` (`statsummary_embedded.res`).
  - Añadidas guías delimitadas con etiquetas en español (`Arma 1..3`, `Cosmético 1..3`, `Equipamiento extra`, `Pestaña Equipamiento`, `Pestaña Estadísticas`, `Atrás`), selección directa en lienzo para hijos internos de envoltorios (`StatData`, `InteractiveHeaders`, `Sheet`) y protección de fondos no interactuables (`Fondo superior`, `Fondo inferior`, `Fondo del inventario`) para que ocultarlos o editarlos nunca colapse ni bloquee los botones superpuestos.

### Verificación

- Verificado **UTF-8 con BOM (`0xEF 0xBB 0xBF`)** en [HudWorkspaceView.xaml](file:///C:/Users/luisi/source/repos/TF2Studio/TF2Studio.App/Views/HudWorkspaceView.xaml) y [ElementDetailWindow.xaml](file:///C:/Users/luisi/source/repos/TF2Studio/TF2Studio.App/Views/ElementDetailWindow.xaml).
- Añadida suite [Phase45NaturalNamesAndChildClampingTests.cs](file:///C:/Users/luisi/source/repos/TF2Studio/TF2Studio.Tests/Phase45NaturalNamesAndChildClampingTests.cs) (`4` casos) y actualizado [Phase25SmartInspectorAndButtonsTests.cs](file:///C:/Users/luisi/source/repos/TF2Studio/TF2Studio.Tests/Phase25SmartInspectorAndButtonsTests.cs) para reflejar etiquetas en español natural.
- `dotnet build TF2Studio.slnx --no-restore --disable-build-servers -m:1`: **0 advertencias, 0 errores**.
- `dotnet test TF2Studio.slnx --no-build --disable-build-servers -m:1`: **296/296 pruebas superadas** (`0` con error, `0` omitidas).

---

## Fase 50 — Lienzo limpio del Menú Principal, simulación de rango y simplificación de tarjetas

### Cambios realizados

- [x] **Lienzo limpio por defecto (`ShowHiddenElements = false`) y revelación contextual de hijos ([HudPreviewVisibilityPolicy.cs](file:///C:/Users/luisi/source/repos/TF2Studio/TF2Studio.HUD/Screens/HudPreviewVisibilityPolicy.cs), [HudWorkspaceViewModel.cs](file:///C:/Users/luisi/source/repos/TF2Studio/TF2Studio.App/ViewModels/HudWorkspaceViewModel.cs), [HudCanvasItemViewModel.cs](file:///C:/Users/luisi/source/repos/TF2Studio/TF2Studio.App/ViewModels/HudCanvasItemViewModel.cs), [HudWorkspaceView.xaml](file:///C:/Users/luisi/source/repos/TF2Studio/TF2Studio.App/Views/HudWorkspaceView.xaml)):**
  - Añadido toggle discreto **Mostrar ocultos** (`ShowHiddenElements`, desactivado por defecto) en la barra del lienzo y excluidos popups contextuales (`MOTD_Panel`, `Notifications_Panel`, `SafeMode`, `StreamListPanel`, `icon_generator`, `CompetitiveAccessInfoPanel`, `RankModelPanel`) junto con elementos `visible "0"` salvo selección explícita o activación del toggle.
  - Los contenedores padre (`Panel de rango`, `Destacado`, `Amigos`, botones compuestos, etc.) se muestran limpios sin cuadros de hijos encima por defecto; únicamente al seleccionar el padre o alguno de sus hijos (`ResolveSelectedParentContainerForOverlay`) se revelan los marcos interactivos internos dentro del padre (con clamping estricto).
- [x] **Simulación clara en cajas del `Panel de rango` (`RankPanel` + `pvprankpanel.res`) ([HudScreenDocument.cs](file:///C:/Users/luisi/source/repos/TF2Studio/TF2Studio.HUD/Models/HudScreenDocument.cs), [HudScreenParser.cs](file:///C:/Users/luisi/source/repos/TF2Studio/TF2Studio.HUD/Screens/HudScreenParser.cs), [HudScreenService.cs](file:///C:/Users/luisi/source/repos/TF2Studio/TF2Studio.HUD/Services/HudScreenService.cs), [HudControlDisplayNames.cs](file:///C:/Users/luisi/source/repos/TF2Studio/TF2Studio.HUD/Screens/HudControlDisplayNames.cs), [Tf2LocalizationService.cs](file:///C:/Users/luisi/source/repos/TF2Studio/TF2Studio.HUD/Localization/Tf2LocalizationService.cs)):**
  - Suprimidos `NoGCMessage` / `NoGCImage` y el `CycleRankTypeButton` suelto cuando existe `RankPanel`, activando la simulación visual de `pvprankpanel.res` con `ResolvePvpRankLayoutOffsets` / `SyncRankPanelChildToVdf` y los 8 hijos en español natural: `Medalla`, `Nombre de usuario`, `Casual / Competitivo`, `Nivel y rango`, `Barra de experiencia`, `Experiencia actual`, `Experiencia siguiente nivel` y `Botón de perfil/ajustes` (con guardado lossless en `pvprankpanel.res` y `mainmenuoverride.res`).
- [x] **Simplificación visual de `Destacado` (`EventPromo`) y `Amigos` (`FriendsContainer`) ([HudScreenParser.cs](file:///C:/Users/luisi/source/repos/TF2Studio/TF2Studio.HUD/Screens/HudScreenParser.cs)):**
  - `Destacado` expuesto en 3 piezas claras (`Destacado` con sincronización de borde/fondo a `EventPromo > Background`, `Título` y `Artículo`).
  - `Amigos` expuesto en 3 piezas claras (`Amigos`, `Título` y `Lista de amigos` simulada visualmente a dos columnas, omitiendo subcontroles internos como `ScrollBar`, `InnerShadow` y `BelowDarken` sin perderlos en el VDF).
- [x] **Fondos y personaje del menú no intrusivos (`IsMenuVisualBackdrop`) ([HudPreviewVisibilityPolicy.cs](file:///C:/Users/luisi/source/repos/TF2Studio/TF2Studio.HUD/Screens/HudPreviewVisibilityPolicy.cs), [HudCanvasItemViewModel.cs](file:///C:/Users/luisi/source/repos/TF2Studio/TF2Studio.App/ViewModels/HudCanvasItemViewModel.cs)):**
  - Etiquetados `Background`, `TFCharacterImage`, `BackgroundFooter`, `FooterLine` y `RankBorder` como `Fondo / Visualización` (`ZPos <= -10`, no hit-testables en lienzo salvo selección directa en Capas).

### Verificación

- Verificado **UTF-8 con BOM (`BOM: EF BB BF`)** en [HudWorkspaceView.xaml](file:///C:/Users/luisi/source/repos/TF2Studio/TF2Studio.App/Views/HudWorkspaceView.xaml).
- Añadida suite [Phase46MainMenuSimAndCleanCanvasTests.cs](file:///C:/Users/luisi/source/repos/TF2Studio/TF2Studio.Tests/Phase46MainMenuSimAndCleanCanvasTests.cs) (`4` casos: política de lienzo limpio y supresión `NoGC*`, simulación y guardado lossless de `RankPanel`/`pvprankpanel.res`, simplificación de 3 piezas en `Destacado`/`Amigos`, y backdrops no interactivos + resolución de tokens).
- `dotnet build TF2Studio.slnx --no-restore --disable-build-servers -m:1`: **0 advertencias, 0 errores**.
- `dotnet test TF2Studio.slnx --no-build --disable-build-servers -m:1`: **300/300 pruebas superadas** (`0` con error, `0` omitidas).

---

## Fase 51 — Diagnóstico/corrección de `classselection.res` (`paintbackground "0"` en `ImagePanel`) y Contornos Cruzados entre pantallas relacionadas

### Diagnóstico y cambios realizados

- [x] **Causa raíz de imágenes invisibles en `tf\custom\PruebaFinal\resource\ui\classselection.res` ([HudScreenParser.cs](file:///C:/Users/luisi/source/repos/TF2Studio/TF2Studio.HUD/Screens/HudScreenParser.cs), [ElementDetailViewModel.cs](file:///C:/Users/luisi/source/repos/TF2Studio/TF2Studio.App/ViewModels/ElementDetailViewModel.cs), [VGUI_DEFAULTS_REFERENCE.md](file:///C:/Users/luisi/source/repos/TF2Studio/docs/VGUI_DEFAULTS_REFERENCE.md)):**
  - Detectado directamente en `tf\custom\PruebaFinal\resource\ui\classselection.res` que los 26 `.vtf`/`.vmt` en `materials\vgui\replay\thumbnails\` sí existían con cabecera `BGRA8888` válida, pero `TF2Studio_ImagenPng_4` (Defensa), `TF2Studio_Image_6` (Asistencia) y los 9 `SubImage` (`scout`..`spy`) habían recibido `"paintbackground" "0"` al editar su imagen (a diferencia de `TF2Studio_ImagenPng_3` Espada, que no tenía `"paintbackground" "0"` y sí se dibujó en TF2). En Source VGUI2, `ImagePanel` pinta `m_pImage` dentro de `PaintBackground()`, por lo que `"paintbackground" "0"` oculta por completo la textura en partida.
  - Además, `scout` conservaba `"image_default"`/`"image_armed"` `"class_sel_sm_scout_inactive"` desincronizados respecto a `SubImage.image`, y `CancelButton` tenía `"xpos" "c-413"` (desplazado hacia el borde izquierdo en resoluciones estrechas, además de ser ocultado nativamente por TF2 `CTFClassMenu` al abrir la selección por primera vez antes de elegir clase inicial).
  - Corregido en `HudScreenParser.SyncElementToVdf`: se prohíbe emitir `"paintbackground" "0"` sobre `ImagePanel`/`CTFImagePanel`/`ScalableImagePanel`/`SubImage` (limpiando entradas `"paintbackground" "0"` heredadas), se sincronizan bidireccionalmente `SubImage.image` + `scaleImage` y todos los estados de `CExImageButton` (`image_default`, `image_armed`, `image_selected`, `activeimage`, `inactiveimage`), y en `ElementDetailViewModel.RebuildLayers` se excluyen popups ocultos con `zpos >= 9000` (como `StartExplanation`) para evitar inflar el `zpos` a `10001+`.
- [x] **Sistema bidireccional de Contornos Cruzados entre pantallas relacionadas ([HudRelatedScreensOverlayService.cs](file:///C:/Users/luisi/source/repos/TF2Studio/TF2Studio.HUD/Screens/HudRelatedScreensOverlayService.cs), [HudOverlayGeometry.cs](file:///C:/Users/luisi/source/repos/TF2Studio/TF2Studio.HUD/Screens/HudOverlayGeometry.cs), [HudScreenCatalog.cs](file:///C:/Users/luisi/source/repos/TF2Studio/TF2Studio.HUD/Screens/HudScreenCatalog.cs), [HitboxInteractionBehavior.cs](file:///C:/Users/luisi/source/repos/TF2Studio/TF2Studio.App/Behaviors/HitboxInteractionBehavior.cs), [HudWorkspaceViewModel.cs](file:///C:/Users/luisi/source/repos/TF2Studio/TF2Studio.App/ViewModels/HudWorkspaceViewModel.cs), [HudWorkspaceView.xaml](file:///C:/Users/luisi/source/repos/TF2Studio/TF2Studio.App/Views/HudWorkspaceView.xaml)):**
  - Implementado `HudRelatedScreensOverlayService` cubriendo: **Menú** (`mainmenuoverride.res` ↔ `matchmakingdashboard.res`), **En partida** (`hudplayerhealth.res`, `hudammoweapons.res`, `hudplayerclass.res`, `hudmediccharge.res`, `targetid.res` con posiciones reales de `scripts/hudlayout.res` + `.res`), e **Inventario** (`charinfopanel.res` ↔ `charinfoloadoutsubpanel.res` / `classloadoutpanel.res` / `statsummary_embedded.res`).
  - Añadido `player_class` (`Retrato de clase`, `resource/ui/hudplayerclass.res`) al catálogo `HudScreenCatalog`.
  - Reemplazado el toggle exclusivo de Matchmaking por **Ver pantallas relacionadas** (`ShowRelatedScreenOutlines`), activando también automáticamente los contornos fantasma no interactivos (`IsHitTestVisible="False"`) al iniciar cualquier arrastre en el lienzo (`BeginCanvasDragCommand` / `EndCanvasDragCommand` vía `HitboxInteractionBehavior`).

### Verificación

- Verificado **UTF-8 con BOM (`BOM: EF BB BF`)** en [HudWorkspaceView.xaml](file:///C:/Users/luisi/source/repos/TF2Studio/TF2Studio.App/Views/HudWorkspaceView.xaml).
- Añadida suite [Phase47ClassSelectionExportAndRelatedOverlaysTests.cs](file:///C:/Users/luisi/source/repos/TF2Studio/TF2Studio.Tests/Phase47ClassSelectionExportAndRelatedOverlaysTests.cs) (`4` casos: limpieza de `"paintbackground" "0"`, sincronización de `SubImage` + estados `CExImageButton` + exportación diferencial de `.vtf`/`.vmt`, y contornos bidireccionales de Menú, En partida con `hudlayout.res` e Inventario) y actualizada la aserción de `ImagePanel` en [Phase36PngAlphaCrosshairAndFontSizeTests.cs](file:///C:/Users/luisi/source/repos/TF2Studio/TF2Studio.Tests/Phase36PngAlphaCrosshairAndFontSizeTests.cs).
- `dotnet build TF2Studio.slnx --no-restore --disable-build-servers -m:1`: **0 advertencias, 0 errores**.
- `dotnet test TF2Studio.slnx --no-build --disable-build-servers -m:1`: **304/304 pruebas superadas** (`0` con error, `0` omitidas).

---

## Fase 52 — Sincronización en bloque/alineación de `Panel de rango` (`pvprankpanel.res`) y selección estable de hijos en Inspector

### Cambios realizados

- [x] **Alineación sin traslapes y movimiento en bloque de `Panel de rango` ([HudScreenParser.cs](file:///C:/Users/luisi/source/repos/TF2Studio/TF2Studio.HUD/Screens/HudScreenParser.cs), [HudCanvasItemViewModel.cs](file:///C:/Users/luisi/source/repos/TF2Studio/TF2Studio.App/ViewModels/HudCanvasItemViewModel.cs), [HudWorkspaceViewModel.cs](file:///C:/Users/luisi/source/repos/TF2Studio/TF2Studio.App/ViewModels/HudWorkspaceViewModel.cs)):**
  - Ajustadas en `HudScreenParser.TryPopulateMainMenuPvpRankSimulation` las cotas de `MedalButton` (dentro del costado izquierdo de `BGPanel`), `NameLabel`, `DescLine1`, `DescLine2` (respetando margen derecho antes de `CycleRankTypeButton`), `ProgressBarsContainer`, `CurrentXPLabel`, `NextLevelXPLabel` y `CycleRankTypeButton`, eliminando el doble marco externo en `RankPanel` y ajustando el tamaño efectivo de fuente en `HudCanvasItemViewModel.RefreshPreviewSubElements` al alto de fila de cada subelemento para evitar traslapes con fuentes personalizadas.
  - Añadido `HudScreenParser.SyncNestedChildrenToParentBounds` (invocado desde `HudCanvasItemViewModel.PreviewBounds`, `SyncFromModel`, `CommitBoundsToModel` y `HudWorkspaceViewModel.SyncNestedChildrenVmsWithParent`) para sincronizar recursivamente en tiempo real y al guardar las coordenadas globales (`CanvasX`/`CanvasY`/`ParentOffsetX`/`ParentOffsetY`) de todos los hijos `NestedChildren` de `RankPanel` (incluyendo los 8 de `pvprankpanel.res` y el control raíz `CycleRankTypeButton`), evitando posiciones residuales abajo tras arrastrar o mover `Panel de rango`.
- [x] **Selección real de hijos desde `Elementos internos (hijos)` sin caída a `null` ([HudPreviewVisibilityPolicy.cs](file:///C:/Users/luisi/source/repos/TF2Studio/TF2Studio.HUD/Screens/HudPreviewVisibilityPolicy.cs), [HudWorkspaceViewModel.cs](file:///C:/Users/luisi/source/repos/TF2Studio/TF2Studio.App/ViewModels/HudWorkspaceViewModel.cs), [HudWorkspaceView.xaml](file:///C:/Users/luisi/source/repos/TF2Studio/TF2Studio.App/Views/HudWorkspaceView.xaml)):**
  - Añadido `HudPreviewVisibilityPolicy.ResolveLayerSelectionUpdate` y enlazado el `ListBox` de **Capas** mediante la propiedad protegida `HudWorkspaceViewModel.SelectedLayerItem` (`SelectedItem="{Binding SelectedLayerItem, Mode=TwoWay}"`), evitando que `LayerItems.Clear()` o un padre colapsado/filtrado coaccione `SelectedItem` de vuelta a `null` al pulsar un hijo en `Elementos internos (hijos)`.
  - Actualizado `SelectChildElement` para expandir automáticamente los ancestros en la lista de capas antes de seleccionar el hijo (tanto en `NestedChildren` normales como en los 8 hijos de `pvprankpanel.res`).

### Verificación

- Verificado **UTF-8 con BOM (`BOM: EF BB BF`)** en [HudWorkspaceView.xaml](file:///C:/Users/luisi/source/repos/TF2Studio/TF2Studio.App/Views/HudWorkspaceView.xaml).
- Añadidos `2` casos nuevos en [Phase46MainMenuSimAndCleanCanvasTests.cs](file:///C:/Users/luisi/source/repos/TF2Studio/TF2Studio.Tests/Phase46MainMenuSimAndCleanCanvasTests.cs) (`RankPanel_MovingParentSyncsAllEightPvpRankChildrenInLockstep_WithZeroOverlap` y `SelectingNestedOrPvpRankChild_FromInspectorList_RetainsActiveSelectionWithoutNullCoercion`).
- `dotnet build TF2Studio.slnx --no-restore --disable-build-servers -m:1`: **0 advertencias, 0 errores**.
- `dotnet test TF2Studio.slnx --no-build --disable-build-servers -m:1`: **306/306 pruebas superadas** (`0` con error, `0` omitidas).

---

## Fase 53 — Estados de imagen en `classselection.res`, ocultación de fondo/modelo 3D, `Suprimir` global y `ContextMenu` universal en el lienzo

### Cambios realizados

- [x] **Sincronización completa de estados de imagen en `scout`..`spy` (`CExImageButton`) ([HudScreenParser.cs](file:///C:/Users/luisi/source/repos/TF2Studio/TF2Studio.HUD/Screens/HudScreenParser.cs)):**
  - Añadido `SyncImageButtonStateKeys` invocado desde `SyncElementToVdf` y `SyncImageButtonStateProperties`: al asignar una imagen a un `CExImageButton` o su `SubImage`, escribe explícitamente `image_default`, `image_armed`, `image_selected` e `image_depressed` (además de actualizar `activeimage`, `inactiveimage` y `teambg_*` si existen), evitando que en TF2 reaparezca la imagen stock al seleccionar o pasar el cursor sobre el botón.
- [x] **Selección y ocultación limpia de fondo y modelo 3D en `classselection.res` ([HudControlDisplayNames.cs](file:///C:/Users/luisi/source/repos/TF2Studio/TF2Studio.HUD/Screens/HudControlDisplayNames.cs), [HudPreviewVisibilityPolicy.cs](file:///C:/Users/luisi/source/repos/TF2Studio/TF2Studio.HUD/Screens/HudPreviewVisibilityPolicy.cs), [HudScreenParser.cs](file:///C:/Users/luisi/source/repos/TF2Studio/TF2Studio.HUD/Screens/HudScreenParser.cs)):**
  - Mapeados `MenuBG`/`ClassMenuBG` → `Fondo de selección de clase` y `TFPlayerModel` → `Modelo 3D` al cargar `classselection.res`, manteniendo `ClassMenuBG` en `ProtectedBackgroundIds`.
  - Añadido `IsClassSelectionSceneBackdrop` en `HudPreviewVisibilityPolicy.ResolveCanvasZPos` (`ZPos <= -10`) para que `TFPlayerModel`, `MenuBG` y `ShadedBar` queden detrás de los botones de clase (`zpos 6`) sin bloquear clics ni colapsar botones, mientras al ocultarlos en VDF (`ModelPanel` / `CTFPlayerModelPanel`) se exportan con `visible "0"`, `enabled "0"`, `alpha "0"`, `wide "1"`, `tall "1"`, `xpos "9999"` y `ypos "9999"`.
- [x] **`Suprimir` (`Delete`) fiable y menú contextual completo en todo componente seleccionable ([HudElementDeletePolicy.cs](file:///C:/Users/luisi/source/repos/TF2Studio/TF2Studio.HUD/Screens/HudElementDeletePolicy.cs), [DeleteKeyCommandBehavior.cs](file:///C:/Users/luisi/source/repos/TF2Studio/TF2Studio.App/Behaviors/DeleteKeyCommandBehavior.cs), [HitboxInteractionBehavior.cs](file:///C:/Users/luisi/source/repos/TF2Studio/TF2Studio.App/Behaviors/HitboxInteractionBehavior.cs), [HudUndoActions.cs](file:///C:/Users/luisi/source/repos/TF2Studio/TF2Studio.App/ViewModels/HudUndoActions.cs), [HudWorkspaceViewModel.cs](file:///C:/Users/luisi/source/repos/TF2Studio/TF2Studio.App/ViewModels/HudWorkspaceViewModel.cs), [HudWorkspaceView.xaml](file:///C:/Users/luisi/source/repos/TF2Studio/TF2Studio.App/Views/HudWorkspaceView.xaml)):**
  - Añadido `HudElementDeletePolicy` y `RemoveNestedChildElementAction`: `Delete` ahora funciona sobre elementos añadidos por el usuario (raíz o hijos, eliminándolos con Undo/Redo), controles nativos ocultables (raíz o hijos, ocultándolos con `visible "0"` y `tf2studio_hidden "1"` con Undo/Redo) y muestra aviso claro en `StatusMessage` para contenedores estructurales protegidos.
  - Actualizado `DeleteKeyCommandBehavior` para enganchar `PreviewKeyDown` en la `Window` contenedora (`Window.GetWindow`), de modo que `Supr` responda aunque el foco esté en botones/listas/manijas laterales (respetando cualquier campo de texto editable).
  - Añadido recurso compartido `CanvasElementContextMenu` (`x:Shared="False"`) con `Editar elemento en detalle...`, `Seleccionar panel contenedor completo`, `Mostrar / Ocultar`, `Copiar`, `Pegar`, `Duplicar` y `Eliminar / Ocultar elemento` tanto en `HudCanvasElementTemplate` como en la capa `IsSelectedNestedChildMovable` (`ZIndex 9998`), junto con selección previa en `PreviewMouseRightButtonDown` dentro de `HitboxInteractionBehavior`.

### Verificación

- Verificado **UTF-8 con BOM (`BOM: EF BB BF`)** en [HudWorkspaceView.xaml](file:///C:/Users/luisi/source/repos/TF2Studio/TF2Studio.App/Views/HudWorkspaceView.xaml).
- Añadidas y actualizadas las pruebas en [Phase47ClassSelectionExportAndRelatedOverlaysTests.cs](file:///C:/Users/luisi/source/repos/TF2Studio/TF2Studio.Tests/Phase47ClassSelectionExportAndRelatedOverlaysTests.cs) (`6` casos totales en esa suite).
- `dotnet build TF2Studio.slnx --no-restore --disable-build-servers -m:1`: **0 advertencias, 0 errores**.
- `dotnet test TF2Studio.slnx --no-build --disable-build-servers -m:1`: **308/308 pruebas superadas** (`0` con error, `0` omitidas).

---

## Fase 54 — Ocultación de etiquetas estorbosas en selección/arrastre y round-trip exacto de `Panel de rango` (`pvprankpanel.res`)

### Diagnóstico y cambios realizados

- [x] **Diagnóstico real en `tf\custom\PruebaFinal` (`mainmenuoverride.res` + `pvprankpanel.res`):**
  - En `PruebaFinal\resource\ui\mainmenuoverride.res`, `RankModelPanel` (el `CPvPRankPanel` independiente que dibuja la medalla 3D ya que `RankPanel` tiene `show_model "0"`) había quedado oculto con `tf2studio_hidden "1"` / `wide "0"` / `tall "0"` / `xpos "9999"`, haciendo desaparecer la medalla en partida; además, al redimensionar `RankPanel` a `351×62`, `BGPanel` conservaba de fábrica `xpos "rs1"`, `ypos "20"`, `wide "260"`, `tall "f40"` (`62 - 40 = 22px` de altura), recortando en TF2 el nombre, líneas descriptivas y barra de XP, y generando offsets negativos (`NameLabel` en `"-28"`, `"-9"` y `ProgressBarsContainer` en `"-92"`, `"24"`) al desfasarse `bgLocal` (`X = 91`).
  - Al recargar `pvprankpanel.res` en `HudScreenParser.TryPopulateMainMenuPvpRankSimulation`, las reglas fijas de simulación sobreescribían con `Math.Min`/`Math.Max` y alturas fijas (`12`/`10`/`6`/`11`) las posiciones guardadas de los hijos modificados por el usuario, causando desfase al cerrar y reabrir la pantalla.
- [x] **Ocultación limpia de etiquetas flotantes al seleccionar o arrastrar ([HudPreviewVisibilityPolicy.cs](file:///C:/Users/luisi/source/repos/TF2Studio/TF2Studio.HUD/Screens/HudPreviewVisibilityPolicy.cs), [HudCanvasItemViewModel.cs](file:///C:/Users/luisi/source/repos/TF2Studio/TF2Studio.App/ViewModels/HudCanvasItemViewModel.cs), [HudWorkspaceViewModel.cs](file:///C:/Users/luisi/source/repos/TF2Studio/TF2Studio.App/ViewModels/HudWorkspaceViewModel.cs), [HudWorkspaceView.xaml](file:///C:/Users/luisi/source/repos/TF2Studio/TF2Studio.App/Views/HudWorkspaceView.xaml)):**
  - Añadido `HudPreviewVisibilityPolicy.ShouldShowInnerCanvasLabel`, `HudCanvasItemViewModel.SuppressFloatingCanvasBadges`, `HudWorkspaceViewModel.ShowIdleOverlayTags` (`!HasSelectedItem && !IsDraggingCanvasElement`) y `HudWorkspaceViewModel.ShowSelectionOverlayLabel` (`HasSelectionOverlay && !IsDraggingCanvasElement`): al haber selección o arrastre en curso, todos los demás elementos y guías muestran solo sus contornos/siluetas sin etiquetas interiores (`M...`, `Armería`), y el elemento seleccionado mantiene su etiqueta únicamente fuera del área interior (`SelectionOverlayLabel`) ocultándose también al arrastrar.
- [x] **Round-trip lossless y sincronización de `BGPanel`/`RankModelPanel` en `Panel de rango` ([HudScreenParser.cs](file:///C:/Users/luisi/source/repos/TF2Studio/TF2Studio.HUD/Screens/HudScreenParser.cs), [HudScreenService.cs](file:///C:/Users/luisi/source/repos/TF2Studio/TF2Studio.HUD/Services/HudScreenService.cs)):**
  - Añadidos `ComputeSafePvpRankBgRect`, `IsStockRankChildBlock` y `SyncPvpRankContainerStateToVdf`: conserva exactos los `xpos`/`ypos`/`wide`/`tall` de hijos modificados al recargar desde `pvprankpanel.res` (aplicando la simulación compacta solo a bloques intactos), adapta `BGPanel`, `StatsContainer` y `XPBar` cuando `RankPanel` cambia de tamaño (evitando el colapso de `22px` en TF2), acota hijos guardados dentro de su contenedor padre para evitar `xpos`/`ypos` negativos, sincroniza `RankModelPanel` al desplazamiento de `RankPanel` y guarda `pvprankpanel.res` desde `HudScreenService.SaveScreenAsync` también cuando solo se redimensiona `RankPanel`.

### Verificación

- Verificado **UTF-8 con BOM (`BOM: EF BB BF`)** en [HudWorkspaceView.xaml](file:///C:/Users/luisi/source/repos/TF2Studio/TF2Studio.App/Views/HudWorkspaceView.xaml).
- Añadidas `2` pruebas nuevas en [Phase46MainMenuSimAndCleanCanvasTests.cs](file:///C:/Users/luisi/source/repos/TF2Studio/TF2Studio.Tests/Phase46MainMenuSimAndCleanCanvasTests.cs) (`RankPanel_AndChildren_RoundTripSaveAndReload_PreservesExactBoundsWithoutDriftOrClipping` y `CanvasFloatingLabels_HideDistractingTagsWhenSelectingOrDragging`).
- `dotnet build TF2Studio.slnx --no-restore --disable-build-servers -m:1`: **0 advertencias, 0 errores**.
- `dotnet test TF2Studio.slnx --no-build --disable-build-servers -m:1`: **310/310 pruebas superadas** (`0` con error, `0` omitidas).

---

## Fase 55 — Filtrado y nombrado de placeholders ocultos en `charinfoloadoutsubpanel.res` (`Menú de Inventario`)

### Cambios realizados

- [x] **Ocultación limpia cuando `Mostrar ocultos` está desactivado ([HudPreviewVisibilityPolicy.cs](file:///C:/Users/luisi/source/repos/TF2Studio/TF2Studio.HUD/Screens/HudPreviewVisibilityPolicy.cs), [HudScreenParser.cs](file:///C:/Users/luisi/source/repos/TF2Studio/TF2Studio.HUD/Screens/HudScreenParser.cs), [HudCanvasItemViewModel.cs](file:///C:/Users/luisi/source/repos/TF2Studio/TF2Studio.App/ViewModels/HudCanvasItemViewModel.cs)):**
  - Añadido `CharInfoLoadoutSubPanel` (`Frame` raíz de `charinfoloadoutsubpanel.res` con `ypos "40"`, `wide "f0"`, `tall "480"`) a `RootLockedContainerNames` en `HudScreenParser`, evitando que se renderice como una caja gigante con etiqueta `Menú de inventario` encima de todo el lienzo.
  - Añadido `HudPreviewVisibilityPolicy.IsInventoryInternalPlaceholder` cubriendo `armory_panel`, `ArmoryPanel`, `backpack_panel`, `BackpackPanel`, `class_loadout_panel`, `ClassLoadoutPanel`, `InspectionPanel`, `CharInfoLoadoutSubPanel` y las etiquetas vacías con `visible "0"` (`ItemsLabel`, `ClassLabel`, `NoSteamLabel`, `NoGCLabel`): desactiva auto-preview, mantiene su visibilidad apagada cuando `Mostrar ocultos` (`ShowHiddenElements`) está en `false`, evita texto fallback encima de contenedores vacíos y los ubica en el fondo (`ResolveCanvasZPos <= -10`) al activar `Mostrar ocultos`.
- [x] **Nombres descriptivos claros en lenguaje natural ([HudControlDisplayNames.cs](file:///C:/Users/luisi/source/repos/TF2Studio/TF2Studio.HUD/Screens/HudControlDisplayNames.cs)):**
  - Actualizados a nombres claros en español: `armory_panel`/`ArmoryPanel` → `Contenedor interno (Armería)`, `backpack_panel`/`BackpackPanel` → `Contenedor interno (Mochila)`, `class_loadout_panel`/`ClassLoadoutPanel` → `Contenedor interno (Equipamiento)` e `InspectionPanel` → `Contenedor auxiliar`.

### Verificación

- Ampliada la verificación en [Phase45NaturalNamesAndChildClampingTests.cs](file:///C:/Users/luisi/source/repos/TF2Studio/TF2Studio.Tests/Phase45NaturalNamesAndChildClampingTests.cs) (`CharInfoLoadoutSubPanel`, `armory_panel`, `InspectionPanel`, `backpack_panel`, `class_loadout_panel`, `ItemsLabel` y nombres descriptivos).
- `dotnet build TF2Studio.slnx --no-restore --disable-build-servers -m:1`: **0 advertencias, 0 errores**.
- `dotnet test TF2Studio.slnx --no-build --disable-build-servers -m:1`: **310/310 pruebas superadas** (`0` con error, `0` omitidas).
