# Análisis de Arquitectura Actual y Plan de Impacto: Mapa de Capas y Dependencias en TF2 Studio

## 1. Visión general de la arquitectura actual

La solución `TF2Studio.slnx` está organizada bajo arquitectura limpia y MVVM estricto en **.NET 10**, separando por completo la lógica de dominio/VGUI de la capa visual WPF:

| Proyecto | Target Framework | Responsabilidad actual |
| :--- | :--- | :--- |
| `TF2Studio.Core` | `net10.0` | Entidades base (`StudioProject`, `UserPreferences`), enums (`AppScreen`, `ProjectType`) y `Result<T>`. |
| `TF2Studio.HUD` | `net10.0` (C# puro, sin WPF) | Parser VDF lossless (`VdfParser`, `VdfSerializer`), resolvedor VGUI (`VguiLayoutResolver`), catálogo de pantallas (`HudScreenCatalog`), políticas de visibilidad/Z (`HudPreviewVisibilityPolicy`), capacidades (`HudControlCapabilityResolver`) y servicios de pantalla (`HudScreenService`, `HudScreenParser`). |
| `TF2Studio.Application` | `net10.0` | Casos de uso de proyectos, interfaces de plataforma (`IDialogService`, `IUndoRedoService`) y `UndoRedoService`. |
| `TF2Studio.Infrastructure` | `net10.0` | Persistencia JSON atómica, carga de plantillas (`Templates/DefaultTF2/`), detección de instalación de TF2 y logging Serilog. |
| `TF2Studio.Models` | `net10.0` | Catálogo, validación y lectura de modelos 3D Source (`.mdl`, `.vpk`, `.obj`). |
| `TF2Studio.App` | `net10.0-windows` (WPF) | Vistas XAML (`HudWorkspaceView.xaml`, `ElementDetailWindow.xaml`), ViewModels (`HudWorkspaceViewModel`, `HudCanvasItemViewModel`, `HudTreeNodeViewModel`), Behaviors (`HitboxInteractionBehavior`) y servicios WPF sobre `WPF-UI 4.3.0` y `CommunityToolkit.Mvvm 8.4.2`. |
| `TF2Studio.Tests` | `net10.0` (xUnit) | Suite de pruebas unitarias e integración sin dependencia de UI Windows (ej. `Phase17` a `Phase65`). |

---

## 2. Cómo funciona actualmente cada subsistema involucrado

### 2.1 Manejo de capas (`zpos`) y renderizado en el lienzo

1. **Modelo (`HudVisualElement`):** Almacena `ZPos` (`int`) leído directamente de la clave `"zpos"` del archivo `.res`.
2. **Política de lienzo (`HudPreviewVisibilityPolicy.ResolveCanvasZPos`):**
   - Actualmente **no aplica una jerarquía global** (`Fondo ← Controles ← Diálogos`). Solo rebaja en el IDE el valor visual `CanvasZPos` para listas blancas específicas:
     - `IsRootScreenLocked` → `-1000`
     - `IsFullscreenTransparentWrapper` (`StatData`, `Sheet`, etc.) → `-950`
     - `IsBackgroundUtilityOverlay` (`CEmbeddedItemModelPanel`, `icon_generator`, etc.) → `-900`
     - `IsProtectedBackground` (`BackgroundFooter`, `FooterLine`, `BackgroundHeader`, `BGPanel`, etc.), `IsMenuVisualBackdrop`, `IsClassSelectionSceneBackdrop` → `Math.Min(currentZPos, -10)`.
   - **Problema raíz detectado:** Esta corrección ocurre **únicamente en memoria para el lienzo del IDE** (`HudCanvasItemViewModel.CanvasZPos`). El valor real `Model.ZPos` en el `.res` no se modifica ni se valida contra oclusiones.
   - **Caso real comprobado (`Templates/DefaultTF2/resource/ui/charinfopanel.res`):** `BackgroundFooter` tiene `"zpos" "1"` y `FooterLine` tiene `"zpos" "2"`, igual o mayor que botones como `BackButton` (`"zpos" "2"`) o controles inferiores de `classloadoutpanel.res`. En el IDE se ven bien porque `ResolveCanvasZPos` los baja a `-10`, pero al exportar a TF2 el juego usa `"zpos" "1"` / `"2"` y tapa los botones inferiores izquierdos.
3. **Binding en Vista (`HudWorkspaceView.xaml`):**
   - Los elementos principales del lienzo usan `HudCanvasItemContainerStyle` con `Panel.ZIndex="{Binding CanvasZPos}"`.
   - Los subelementos internos (`PreviewSubElements`) usan `Panel.ZIndex="{Binding ZPos}"` directamente.
   - No existe un modo visual de "Mapa de Capas" por colores ni un detector geométrico de oclusión (`Rect.IntersectsWith` + comparación de `ZPos`).

### 2.2 Dependencias posicionales (`pin_to_sibling`, padre-hijo y acoplamiento C++)

1. **Resolución al cargar (`HudScreenParser.ResolvePinnedChainsTopologically`):**
   - Construye un recorrido recursivo con detección básica de ciclos (`visited` / `visiting`) para resolver cadenas `C → B → A` mediante `VguiLayoutResolver.ResolvePinnedElement`.
   - **Limitación actual:** Solo se ejecuta al parsear o recargar la pantalla, **no durante el arrastre o edición en vivo** en `HudWorkspaceViewModel`.
2. **Comportamiento al mover/guardar (`HudScreenParser.SyncElementToVdf`):**
   - Si un elemento tiene `pin_to_sibling` heredado pero el usuario lo arrastra sin haber marcado `PinToSiblingModifiedByUser`, `SyncElementToVdf` **elimina automáticamente** `pin_to_sibling` y `pin_to_sibling_corner` para evitar desfases en Source VGUI.
   - Si `PinToSibling` sí fue editado en el Inspector (`OnInspectorPinToSiblingChanged` / `ClearPinToSibling`), `HudScreenService.DetachPinToSiblingPreservingBounds` recalcula coordenadas absolutas.
   - **Problema raíz:** El usuario no ve en el lienzo qué elemento depende de cuál, ni recibe aviso al mover un ancla (`DependedBy`) o al seleccionar un elemento dependiente (`DependsOn`).
3. **Acoplamientos especiales y límites padre-hijo:**
   - `MatchmakingTopBarSync` gestiona reglas acopladas de C++ (`TopBar`, `QuitButton`, `FindAGameButton`) con avisos de texto (`GetLockedNotice`, `GetSyncNotice`).
   - `HudControlCapabilityResolver` define qué controles permiten movimiento/redimensionado, pero no expone un modelo unificado de grafo de dependencias.

### 2.3 Reutilización entre pantallas y subpaneles

- `HudRelatedScreensOverlayService` agrupa relaciones fijas en tres grupos (`MenuGroup`, `InGameGroup`, `InventoryGroup`) para dibujar contornos fantasma de otras pantallas (`BuildRelatedOutlinesAsync`).
- `HudOverlayGeometry.BuildScreenContextualGuides` dibuja guías contextuales específicas (ej. `charinfoloadoutsubpanel.res` dentro de `charinfopanel.res`).
- **Limitación actual:** Estas relaciones están dispersas en listas estáticas; falta metadata explícita por elemento que indique en qué otras pantallas `.res` aparece o impacta un cambio.

### 2.4 Sistema actual de notificaciones al usuario

- `HudWorkspaceViewModel` solo expone `StatusMessage` (texto en barra de estado inferior) y diálogos modales (`IDialogService`).
- Aunque `WPF-UI 4.3.0` ya está referenciado en `TF2Studio.App.csproj`, sus controles `Snackbar` / `InfoBar` aún no se utilizan para alertas contextuales no bloqueantes.

---

## 3. Componentes, funciones y pruebas afectadas por los nuevos cambios

### 3.1 Capa de Dominio HUD (`TF2Studio.HUD`)

| Archivo / Clase | Estado | Qué cambia y por qué |
| :--- | :--- | :--- |
| `Models/HudVisualElement.cs` | Modificar | Exponer propiedades calculadas/auxiliares de rol de capa (`HudLayerBand`) y metadatos de bloqueo/reutilización sin romper serialización VDF. |
| `Models/HudControlCapabilities.cs` | Modificar | Unificar clasificación de capacidad de movimiento (`Free`, `Pinned`, `EngineLocked`, `SizeOnly`) consumible por alertas y lienzo. |
| `Screens/HudPreviewVisibilityPolicy.cs` | Modificar | Evolucionar `ResolveCanvasZPos` hacia bandas jerárquicas explícitas (`Fondo ← Controles ← Diálogos`) manteniendo compatibilidad con pruebas actuales; añadir clasificación de banda Z (`ResolveLayerBand`). |
| `Screens/HudLayerOcclusionAnalyzer.cs` | **Nuevo** | Servicio puro que detecta solapamientos geométricos donde un fondo o decoración cubre controles interactivos (`ZPos` real en VDF) y sugiere `zpos` seguro para exportar. |
| `Screens/HudDependencyGraph.cs` | **Nuevo** | Construye el DAG de la pantalla (`PinToSibling`, `NestedChild`, `EngineCoupled`), calcula `DependsOn` / `DependedBy`, orden topológico y detección de ciclos (`DagAlgorithms.Net` o implementación DAG en C# puro). |
| `Screens/HudScreenParser.cs` | Modificar | Exponer método ligero de re-evaluación topológica en memoria para actualizar posiciones dependientes en vivo tras mover un ancla sin re-parsear todo el archivo. |
| `Screens/HudRelatedScreensOverlayService.cs` | Modificar | Exponer consultas inversas (`GetConsumerScreensForElement`) para mostrar en el inspector/toast si un elemento se reutiliza en otras pantallas. |

### 3.2 Capa de Presentación WPF (`TF2Studio.App`)

| Archivo / Clase | Estado | Qué cambia y por qué |
| :--- | :--- | :--- |
| `ViewModels/HudCanvasItemViewModel.cs` | Modificar | Agregar `LayerBand`, `LayerColorHex` (para modo Mapa de Capas), `IsLayerMapMode`, `IsOccludingControls`, `DependencySummary` y recálculo de `CanvasZPos` según modo. |
| `ViewModels/HudWorkspaceViewModel.cs` | Modificar | Integrar `IsLayerMapMode` (toggle), reconstrucción de `HudDependencyGraph` al cargar/editar, actualización en vivo de dependientes al arrastrar un ancla, comandos de corrección rápida (`FixBackgroundOcclusionCommand`, `DetachPinToSiblingCommand`) y emisión de eventos para `Snackbar`/`InfoBar`. |
| `Behaviors/HitboxInteractionBehavior.cs` | Modificar | Notificar inicio/fin de arrastre para disparar recálculo en vivo de dependientes y evitar mover elementos marcados como `EngineLocked`. |
| `Views/HudWorkspaceView.xaml` | Modificar | 1) Toggle `Vista Normal` / `Mapa de Capas`; 2) DataTrigger/estilo visual para cajas de color por capa Z con etiqueta `Id · Z`; 3) Capa de overlay con `ItemsControl` de flechas direccionales (`DependsOn` / `DependedBy`); 4) Contenedor `ui:SnackbarPresenter` y `ui:InfoBar` para alertas no bloqueantes. |
| `Views/ElementDetailWindow.xaml` | Modificar (menor) | Mostrar indicadores de banda Z y dependencias directas al inspeccionar subelementos. |

### 3.3 Pruebas existentes afectadas (`TF2Studio.Tests`)

Al modificar `ResolveCanvasZPos`, `PinToSibling` y visibilidad de capas, se deben validar y/o extender las siguientes suites existentes:

| Archivo de prueba | Métodos relevantes actuales | Impacto esperado |
| :--- | :--- | :--- |
| `Phase17LockHideAndTopBarTests.cs` | `ResolveCanvasZPos` sobre `MainMenuOverride`, `MovingTopBarChildAndPinnedControl_ClearsPinCornerAndPinToSiblingAnchors`, `MatchmakingTopBarSync` notices | Verificar que las nuevas bandas Z mantengan el orden relativo esperado y que los avisos sigan coherentes. |
| `Phase19UxLayersAndGuidesTests.cs` | `PinToSibling_ResolvesOutOfOrderTopologicalChains_AndValveCornerIndices` | Extender para validar el grafo bidireccional (`DependsOn`/`DependedBy`) sobre cadenas fuera de orden. |
| `Phase26MultiResAnchorsAndUxTests.cs` | `PinToSiblingAndDuplicateElement_SaveLosslessly...`, `PinToSibling_AssignThenClear...`, `DetachPinToSibling_PreservesCompactSize...` | Asegurar que el desanclado rápido desde Toast/Inspector conserve exactamente la lógica lossless actual. |
| `Phase37DetailNavAndTopBarBlockMoveTests.cs` | `MatchmakingTopBarSync_CombinedFindAGameAndQuitButtonMoves...` | Validar que el grafo reconozca acoplamientos `TopBar`/`QuitButton` sin bloquear movimientos válidos. |
| `Phase40ScoreboardAndPlayerClassTests.cs` | `ResolveCanvasZPos` en `ShadedBar` / `MainBG` (`<= -10`) | Compatible si la banda `Fondo` mantiene `Z <= -10`. |
| `Phase45NaturalNamesAndChildClampingTests.cs` | `IsProtectedBackground` y `ResolveCanvasZPos` (`BackgroundHeader < BackButton`) | Compatible; reforzar con caso `BackgroundFooter` vs `BackButton`. |
| `Phase46MainMenuSimAndCleanCanvasTests.cs` | `ResolveCanvasZPos` en `TFCharacterImage < RankPanel / EventPromo / Friends` | Compatible; la jerarquía `Fondo ← Controles ← Diálogos` preserva este invariante. |
| `Phase47ClassSelectionExportAndRelatedOverlaysTests.cs` | `RelatedScreensOverlay_*` y `ResolveCanvasZPos` en `MenuBG / TFPlayerModel / ShadedBar` | Compatible; se ampliará con consultas de reutilización por elemento. |
| `Phase65EditorPolishTests.cs` | `ChainedPinToSiblingAndArithmeticExpressions_ResolveWithoutStacking` | Validar que el grafo y re-evaluación en vivo respeten expresiones aritméticas encadenadas. |

---

## 4. Cómo se va a solucionar de forma segura y progresiva

1. **Separación entre "Z de vista en IDE" y "Z real de exportación VDF":**
   - El IDE seguirá mostrando `Fondo ← Controles ← Diálogos` para que ningún botón quede inaccesible al editar.
   - Sin embargo, `HudLayerOcclusionAnalyzer` inspeccionará el `Model.ZPos` real y, si detecta que un fondo tapa un botón en el `.res` (como `BackgroundFooter` en `charinfopanel.res`), mostrará un `InfoBar` con botón **"Corregir Z-Order en archivo"**, escribiendo `zpos` seguro en el VDF solo con confirmación del usuario (preservando la edición lossless).
2. **Modo "Mapa de Capas" sin duplicar lógica:**
   - Un único flag `IsLayerMapMode` en `HudWorkspaceViewModel` alterna el template visual de `HudCanvasItemViewModel` entre texturas reales y bloques geométricos coloreados por banda Z, manteniendo intactos hitboxes, selección y zoom.
3. **Grafo de dependencias y actualización en vivo:**
   - `HudDependencyGraph` se construye en `TF2Studio.HUD` (testeable al 100 % en xUnit sin UI).
   - Al mover un ancla `A`, el ViewModel consulta `graph.GetDependentsTopologically(A)` y recalcula en memoria las posiciones de `B, C...` al instante, mientras `HudWorkspaceView.xaml` dibuja flechas direccionales en una capa `Canvas` dedicada (`IsHitTestVisible="False"`).
4. **Alertas no bloqueantes con `WPF-UI 4.3.0`:**
   - Se usará `SnackbarService` / `SnackbarPresenter` ya incluido en `WPF-UI` para notificar dependencias al seleccionar o arrastrar, evitando popups modales repetitivos y ofreciendo acciones directas (*"Desanclar"*, *"Ir al ancla"*, *"Corregir Z"*).
