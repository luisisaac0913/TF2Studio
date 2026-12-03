# Plan Maestro: Evolución al Siguiente Nivel — TF2 Studio

> **Propósito del documento:** Hoja de ruta integral (funcional y técnica) para llevar a **TF2 Studio** desde un editor funcional de `.res` hacia un IDE completo y pulido para la creación de HUDs de *Team Fortress 2*, basándose en la auditoría visual de las 20 pantallas y modales actuales del proyecto.
>
> **Alcance:** Cubre exclusivamente el editor de HUD, flujos de proyecto, herramientas globales y módulo `Proyecto` (deja fuera el módulo de Modelos 3D por decisión de alcance actual). Mantiene la regla base de TF2 Studio: **nunca generar HUDs desde cero**; toda edición parte de `Templates/DefaultTF2/` mediante parsing y serialización VDF sin pérdidas.

---

## 1. Prioridad Previa: Paquetes NuGet, Extensiones y Restricciones Técnicas

Antes de escribir código en cualquiera de las ramas de este plan, se debe respetar la política de dependencias del repositorio:

### 1.1 Stack actual (sin paquetes NuGet nuevos requeridos)
Todas las capacidades descritas en las Fases/Ramas 1, 2 y 3 de este plan se implementan **100% con el stack ya instalado en la solución (`TF2Studio.slnx`)**, evitando riesgos de incompatibilidad entre `net10.0` (`TF2Studio.HUD`, `TF2Studio.Core`, `TF2Studio.Application`, `TF2Studio.Infrastructure`) y `net10.0-windows` (`TF2Studio.App`):
* **MVVM y Comandos:** `CommunityToolkit.Mvvm` (ya instalado).
* **Interfaz y Controles Modernos:** `WPF-UI 4.3.0` (ya instalado).
* **Renderizado, Geometría y Guías en Lienzo:** WPF nativo (`System.Windows.Media`, `DrawingVisual`, `Adorner` / `Canvas`, `TransformGroup`).
* **Parsing VDF / VTF / VMT / Localización UTF-16 LE / Audio WAV PCM:** Motores propios en C# puro dentro de `TF2Studio.HUD`.
* **Pruebas:** `xUnit` en `TF2Studio.Tests`.

### 1.2 Paquetes NuGet opcionales (solo si se aprueba ampliar alcance en el futuro)
| Paquete NuGet | Proyecto destino | Propósito | Prioridad |
| :--- | :--- | :--- | :--- |
| **Ninguno** | — | Todo el plan actual funciona sin dependencias externas nuevas. | **Predeterminada** |
| `NAudio` (opcional) | `TF2Studio.App` | Únicamente si en el futuro se decidiera importar `.mp3`/`.ogg`/`.flac` y transcodificarlos automáticamente a WAV PCM 16-bit en `Proyecto → Sonidos`. | **Baja / Diferida** (requiere aprobación explícita antes de instalar) |

### 1.3 Reglas de arquitectura obligatorias en todas las ramas
1. **MVVM estricto:** Cero lógica de negocio en archivos `*.xaml.cs` (usar `Behaviors` adjuntos y `ICommand` en ViewModels).
2. **Codificación XAML:** Todo `.xaml` creado o modificado debe guardarse en **UTF-8 con BOM (`0xEF 0xBB 0xBF`)** para preservar acentos y caracteres en español.
3. **Separación de Target Frameworks:** La lógica VDF, VGUI, localización y generación de `.cfg` vive en `TF2Studio.HUD` (`net10.0`); los diálogos, pickers, cursores y WPF viven en `TF2Studio.App` (`net10.0-windows`).
4. **Etapa actual:** Desarrollo y pruebas en Debug (`F5`). **No** crear perfiles de publicación Release ni instaladores de Windows todavía.
5. **Validación continua:** Cada rama debe cerrar con `0` advertencias, `0` errores en `dotnet build`, `100%` de pruebas pasando en `dotnet test`, verificación real con `F5` dentro de TF2 y actualización de `docs/PROGRESS.md`.

---

## 2. Diagnóstico Actual y Visión de Producto (Perspectiva No Técnica)

Al revisar las 20 vistas actuales de TF2 Studio (Inicio, Nuevo proyecto, Inventario, Tienda, Selector de modo, Clase, Equipamiento, Menú principal, Salud, Munición, Marcador, Tiempo de partida, Carga Medic, menús superiores y las 4 pestañas de `Proyecto`), se identifican cuatro áreas claras de mejora para el usuario final:

1. **Comodidad al iniciar y probar:** Hoy los proyectos nuevos sugieren por defecto una carpeta temporal (`AppData\Local\Temp\...`), instalar en TF2 requiere entrar al submenú *Herramientas* cada vez, y cuando varios elementos están encimados (como la cruz de Salud bajo los íconos de estado) cuesta seleccionarlos con el mouse.
2. **Lienzo más limpio y comprensible:** En pantallas como *Inventario*, *Equipamiento*, *Clase*, *Menú principal* y *Marcador*, los cuadros emergentes contextuales (tooltips de explicación, paneles MvM, tarjetas al pasar el cursor) tapan el centro del diseño aunque el usuario solo quiera editar la vista normal. Además quedan algunos textos técnicos sin traducir (`SHOWRARITYCOMBOBOX`, `%EXPLANATIONNUMBER%`, `%attriblist%`).
3. **Precisión de diseño sin esfuerzo:** Alinear elementos a ojo es lento; faltan guías magnéticas (como en Figma/Photoshop), selección múltiple para mover grupos de controles juntos y una vista previa del **HUD compacto (`cl_hud_minmode 1`)** dentro del mismo editor.
4. **Cobertura completa de lo que más se personaliza en TF2:** Además de las 11 pantallas actuales, los creadores de HUDs siempre modifican el **registro de bajas (Killfeed)**, los **números de daño flotantes**, el **Target ID** (vida del enemigo/aliado al apuntar), las **barras de habilidad/ítem**, la **paleta global de colores y fuentes (`ClientScheme.res`)** y una **mira personalizada**.

---

## 3. Hoja de Ruta Detallada por Ramas

---

### Rama 1 (`feat/ux-capas-y-guias`): Calidad de Vida, Capas, Limpieza Visual y Guías Magnéticas

#### 3.1 Experiencia de Usuario (No Técnico)
* **Proyectos guardados en un lugar real:** Al crear un proyecto nuevo, la ruta por defecto será `Documentos\TF2Studio\` en lugar de `Temp\`. En la lista de *Proyectos recientes* del inicio, el menú `...` permitirá *Abrir carpeta*, *Duplicar proyecto* y *Quitar de la lista*.
* **Instalación en un clic:** Botón **`Instalar en TF2`** directo en la barra superior junto a *Guardar*, con indicador visual si la ruta de TF2 no está configurada.
* **Panel de Capas (Layers):** Una pestaña o panel lateral filtrable que lista todos los elementos de la pantalla actual con su nombre amigable, tipo, ícono de ojo (visible/oculto) y candado. Hacer clic en la lista selecciona el elemento en el lienzo aunque esté debajo de otros 10 paneles.
* **Lienzo despejado:** Separación clara entre *Ver → Elementos ocultos* (`visible "0"`) y *Ver → Overlays y tooltips contextuales* (apagado por defecto para ocultar carteles como *Ordenando artículos*, *Mejoras de clase y arma*, *Equipamiento de burlas*, `mouseOverItemPanel` y `MvMScoreboard`).
* **Vista previa de HUD Compacto (`cl_hud_minmode`):** Un botón/check en el menú *Ver* para alternar en vivo entre el diseño normal y el diseño `minmode`, editando las coordenadas `*_minmode` directamente en pantalla.
* **Guías magnéticas:** Al arrastrar un elemento, aparecen líneas guía azules/cian al alinearse con el centro del monitor (`427, 240`), los bordes del lienzo o los bordes/centros de otros elementos.

#### 3.2 Especificación Técnica
1. **Persistencia y Home (`TF2Studio.Infrastructure`, `TF2Studio.App`):**
   * `RecentProjectsService` / `NewProjectViewModel`: cambiar ruta inicial a `Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "TF2Studio")`.
   * Agregar comandos `OpenProjectFolderCommand`, `DuplicateProjectCommand` y `RemoveFromRecentCommand` en `HomeViewModel`.
2. **Panel de Capas (`TF2Studio.App`):**
   * Exponer en `HudWorkspaceViewModel` una vista filtrada `LayerItems` (`CollectionViewSource` o lista sincronizada con `CanvasItems` ordenada por `CanvasZPos` descendente) + propiedad `LayerSearchText`.
   * Sincronización bidireccional: seleccionar en Capas selecciona en `CanvasItems` (y viceversa), sin lógica en `*.xaml.cs`.
3. **Filtro de Overlays Contextuales y Tokens (`TF2Studio.HUD`):**
   * En `HudPreviewVisibilityPolicy`, agregar categoría `IsContextualOverlay(HudVisualElement)` (detectando `Explanation*`, `MVMUpgrade*`, `MvMScoreboard`, `mouseOverItemPanel`, `ClassHighlightPanel`, `NotificationsPresentPanel`, `armory_panel` cuando no estén seleccionados) controlada por `ShowContextualOverlays` (default `false`).
   * Ampliar `Tf2LocalizationService` / `ElementMockPreviewResolver` con diccionario de vista previa para tokens faltantes (`%EXPLANATIONNUMBER%` → `1`, `%attriblist%` → `+15% vel. movimiento`, `%taunt%` → `G`, `SHOWRARITYCOMBOBOX` → `Rareza`, `SORTBYCOMBOBOX` → `Ordenar por`, `NameFilterTextEntry` → `Buscar artículo...`).
4. **Resolución de `pin_to_sibling` y `minmode` en vivo (`TF2Studio.HUD`):**
   * En `VguiLayoutResolver` / `HudScreenParser`: resolver dependencias topológicas de `pin_to_sibling` + `pin_corner_to_sibling` (usando posición resuelta del hermano dentro de la misma pantalla) para mejorar fidelidad en `scoreboard.res`, `hudobjectivetimepanel.res` y `classloadoutpanel.res`.
   * Agregar parámetro `bool useMinmode` a `VguiLayoutResolver.ResolveElement(...)` y `HudWorkspaceViewModel.IsMinmodePreview`: cuando esté activo, prioriza `xpos_minmode`, `ypos_minmode`, `wide_minmode`, `tall_minmode`, `font_minmode` y al arrastrar edita directamente las claves `*_minmode`.
5. **Guías Magnéticas (`TF2Studio.App`):**
   * Crear `TF2Studio.HUD/Layout/SnapGuideCalculator.cs` (puro C# en `net10.0`, testeable): recibe bounds activos, lista de bounds de la pantalla y tamaño `854×480`; retorna posición ajustada (umbral `4.0` px) y lista de segmentos `SnapGuideLine(X1, Y1, X2, Y2, Orientation)`.
   * En `HitboxInteractionBehavior`, invocar el cálculo durante `OnDragDelta` (desactivable manteniendo `Alt` o mediante toggle *Ver → Ajustar a guías*) y enlazar `ActiveSnapLines` en `HudWorkspaceView.xaml`.

---

### Rama 2 (`feat/nuevas-pantallas-hud`): Nuevas Pantallas En Partida y Editor Global `ClientScheme.res`

#### 4.1 Experiencia de Usuario (No Técnico)
* **5 nuevas pantallas esenciales en el árbol lateral (*En partida*):**
  1. **Números de daño:** mover y cambiar color/tamaño/fuente del daño que aparece sobre los enemigos al golpearlos.
  2. **Medidor de ítem / clase:** mover la barra de carga del Demoman, Jarate, Mad Milk, invisibilidad del Spy o Phlog.
  3. **Target ID (Al apuntar):** personalizar la tarjeta con nombre y vida del compañero o enemigo al que estás apuntando.
  4. **Killfeed (Registro de bajas):** mover la esquina superior derecha donde salen las bajas y ajustar su ancho/espaciado.
  5. **Panel de espectador / muerte:** editar la salud y tarjeta que salen al morir o espectar a otro jugador.
* **Editor de Colores y Fuentes Globales (*Herramientas → Colores y Fuentes del HUD*):**
  * Cambiar de un solo golpe los colores principales del HUD (ej. `TanLight`, `TanDark`, `HealthBuff`, `Orange`) o el tamaño de las fuentes globales sin ir archivo por archivo, viendo el resultado reflejado al instante en el lienzo.

#### 4.2 Especificación Técnica
1. **Registro de nuevas pantallas (`TF2Studio.HUD/Screens/HudScreenRegistry.cs`):**
   * `huddamageaccount.res` (`CDamageAccountPanel`) — *Números de daño*.
   * `huditemeffectmeter.res` (`HudItemEffectMeter` + contenedor en `scripts/hudlayout.res`) — *Medidores de clase*.
   * `targetid.res` (`CMainTargetID`, `CSpectatorTargetID`, `CSecondaryTargetID`) — *Target ID*.
   * `HudDeathNotice` dentro de `scripts/hudlayout.res` — *Killfeed* (pantalla virtual dedicada sobre `scripts/hudlayout.res` para editar `xpos`, `ypos`, `wide`, `tall`, `MaxDeathNotices`, `LineHeight`, `CornerGap`, colores de fondo).
   * `freezepanel_basic.res` y `spectatorguihealth.res` — *Panel de muerte / espectador*.
   * Todas estas plantillas ya existen dentro de `Templates/DefaultTF2/` (o se verifica su extracción exacta desde `tf2_misc_dir.vpk` en pruebas).
2. **Editor de `ClientScheme.res` (`TF2Studio.HUD` + `TF2Studio.App`):**
   * Ampliar `ClientSchemeService.cs` con escritura lossless sobre secciones `"Colors"` y `"Fonts"`:
     * `ListNamedColors(VdfDocument)` / `UpdateNamedColor(VdfDocument, string key, RgbaColor)`.
     * `ListFonts(VdfDocument)` / `UpdateFontTallAndWeight(VdfDocument, string fontName, int tall, int weight)` (respetando bloques `"1"`..`"5"`).
   * Crear `ClientSchemeEditorViewModel` + `ClientSchemeEditorWindow.xaml` (UTF-8 BOM, MVVM estricto, reutilizando `ColorPickerWindow`).
   * Al guardar en `ClientSchemeEditorWindow`, invalidar caché de `ClientSchemeService` y refrescar inmediatamente `CanvasItems` de la pantalla activa.

---

### Rama 3 (`feat/pro-multiseleccion-y-miras`): Selección Múltiple, Aspect Ratios y Miras HUD

#### 5.1 Experiencia de Usuario (No Técnico)
* **Selección múltiple:** Mantener `Shift + Clic` (o arrastrar un recuadro sobre el fondo vacío con clic izquierdo) para seleccionar varios controles a la vez, moverlos en bloque y usar botones rápidos en la barra (*Alinear a la izquierda / centro / derecha / arriba / abajo*).
* **Vista previa de monitores (`16:9`, `16:10`, `4:3`):** Un selector en la cabecera del lienzo para comprobar que los elementos anclados con `c` / `r` / `f` no se corten ni se encimen en resoluciones cuadradas o ultrawide.
* **Miras personalizadas en `Proyecto`:** Nueva pestaña **Miras (Crosshair)** dentro de *Proyecto → Configuración de Proyecto...* que permite elegir entre:
  * **Mira estándar de TF2** (tamaño, color RGB, archivo de mira en `cfg/tf2studio_base.cfg`).
  * **Mira HUD centrada** (usando fuente de íconos o un `CExLabel` centrado en `scripts/hudlayout.res` con color, tamaño y opacidad personalizables, además de cambio de color al hacer daño opcional vía `hudanimations_tf.txt` o estado base).

#### 5.2 Especificación Técnica
1. **Multiselección y Alineación (`TF2Studio.App`, `TF2Studio.HUD`):**
   * En `HudWorkspaceViewModel`: colección `ObservableCollection<HudCanvasItemViewModel> SelectedItems` + `SelectionMarqueeRect`.
   * Acción compuesta Undo/Redo (`BatchMoveElementsAction : IUndoableAction`) para deshacer/rehacer movimientos o alineaciones grupales en un solo `Ctrl+Z`.
2. **Aspect Ratios dinámicos (`TF2Studio.HUD/Layout/VguiLayoutResolver.cs`):**
   * Parametrizar `ScreenWidth` en el lienzo (`854` para `16:9`, `768` para `16:10`, `640` para `4:3`, manteniendo base vertical `480` de VGUI) y recalcular `CanvasItems` al cambiar el selector en `HudWorkspaceViewModel`.
3. **Módulo de Miras (`TF2Studio.Core`, `TF2Studio.HUD`, `TF2Studio.App`):**
   * Agregar `CrosshairSettings` a `ProjectExtrasConfig.cs` (`UseHudCrosshair`, `CrosshairGlyph`, `Size`, `ColorRgba`, `GameCrosshairScale`, `GameCrosshairFile`, `GameCrosshairColor`).
   * Crear `HudCrosshairService.cs` para inyectar/remover limpiamente `"TF2StudioCrosshair"` en `scripts/hudlayout.res` (con `xpos "cs-0.5"`, `ypos "cs-0.5"`, `proportionaltoparent "1"`) sin alterar otros bloques, y sincronizar `cl_crosshair_*` en `Tf2CfgGeneratorService`.

---

## 4. Plan de Verificación y Cierre por Rama

Cada rama deberá superar obligatoriamente estos controles antes de hacer `git merge` a `main`:

1. **Integridad XAML y Arquitectura:**
   * Verificar BOM UTF-8 (`0xEF 0xBB 0xBF`) en todos los `.xaml` nuevos o editados.
   * Confirmar que todos los `*.xaml.cs` permanecen libres de lógica de negocio.
2. **Compilación y Pruebas Automatizadas:**
   * `dotnet build TF2Studio.slnx --no-restore` → `0` advertencias, `0` errores.
   * `dotnet test TF2Studio.slnx --no-build` → `100%` superadas, añadiendo suite dedicada por rama (`Phase19...Tests.cs`, `Phase20...Tests.cs`, `Phase21...Tests.cs`).
3. **Prueba Real con `F5` y dentro de TF2:**
   * Instalar el HUD generado en `tf/custom/` y verificar en partida real (DirectX 9+, `cl_hud_minmode` 0 y 1, y servidor `sv_pure 1`) que las posiciones, colores, fuentes, sonidos y miras coinciden 1:1 con el lienzo.
4. **Documentación:**
   * Registrar cambios, decisiones técnicas y conteo actualizado de pruebas en `docs/PROGRESS.md`.
