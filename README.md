# TF2 Studio

**TF2 Studio** es una aplicación de escritorio para Windows (`.NET 10` + `WPF`) pensada para que cualquier jugador de **Team Fortress 2** pueda personalizar su **HUD** y preparar sus propios **modelos 3D (armas y personajes)** de forma visual, sin tener que editar manualmente archivos `.res`, coordenadas VGUI o carpetas internas de `tf/custom/`.

---

## Propósito y qué se intenta lograr

Modificar Team Fortress 2 suele ser frustrante si no conoces KeyValues (`.res` / `ClientScheme.res`), coordenadas relativas (`c-208`, `r50`, `pin_to_sibling`), empaquetado `.vtf`/`.vmt` o la estructura de compilación de Source Engine (`.mdl` + `.vvd` + `.dx90.vtx`).

Con **TF2 Studio** buscamos:

1. **No reinventar la rueda ni romper el juego:** todo proyecto HUD parte de los archivos originales de TF2 (`Templates/DefaultTF2/`, 305 archivos base), conservando intactas directivas `#base`, condicionales `[$WIN32]`, comentarios y propiedades que no hayas editado.
2. **Edición visual directa:** arrastrar elementos en el lienzo, cambiar colores con selector visual, ajustar capas (`zpos`), quitar bordes originales, insertar imágenes `PNG` (convertidas automáticamente a `.vtf` + `.vmt`) y gestionar modelos 3D reales del juego desde `tf2_misc_dir.vpk`.
3. **Instalación segura:** detectar automáticamente la carpeta de TF2 en Steam (o elegirla manualmente), avisar si ya existe otro HUD instalado en `tf/custom/` y crear copias de seguridad en `Backups/` antes de sobrescribir.

---

## Cómo se usa (flujo básico)

1. **Crea o abre un proyecto** desde **Inicio**:
   - Elige **HUD** para personalizar pantallas del menú e interfaz en partida.
   - Elige **Modelo** (y selecciona **Arma** o **Personaje**; la aplicación recuerda tu elección al volver a abrir el proyecto).
2. **Edita visualmente:**
   - **En HUD:** selecciona una pantalla del árbol izquierdo (*Salud*, *Inventario*, *Menú principal*, *Marcador*, etc.), mueve o redimensiona hitboxes, agrega textos/figuras/`PNG`/`GIF` o haz clic derecho → **Editar en detalle...** para controlar capas (`zpos`), bordes y vistas aisladas.
   - **En Modelos 3D:** explora el catálogo real extraído desde `tf2_misc_dir.vpk` (cientos de armas y modelos de clases de TF2), rótalos en el visor 3D o usa **`IMPORTAR`** para cargar un modelo propio (`.obj`, `.fbx`, `.glb`, `.mdl` o `.zip`) y validar automáticamente si cumple los requisitos de Source Engine.
3. **Exporta o instala en TF2:**
   - En **HUD:** usa `Archivo → Exportar` para generar una carpeta lista o instalar directo en `tf/custom/<NombreHUD>/`.
   - En **Modelos 3D:** usa **`Descargar`** para empaquetar un `.zip` listo (`models/` + `materials/`) o **`Incrustar en TF2`** para copiarlo a `tf/custom/<NombreProyecto>/`.

---

## Capturas de pantalla (versión actual en pruebas)

### 1. Inicio y gestión de proyectos
![Pantalla de Inicio](docs/screenshots/01-inicio.png)

### 2. Modal de Nuevo Proyecto (HUD vs Modelo)
![Modal Nuevo Proyecto](docs/screenshots/02-nuevo-proyecto.png)

### 3. Editor Visual de HUD
![Editor Visual de HUD](docs/screenshots/03-editor-hud.png)

### 4. Modal "Editar en detalle" (capas `zpos` y bordes)
![Modal Editar en detalle](docs/screenshots/04-editar-en-detalle.png)

### 5. Selector y Visor 3D de Modelos (malla real desde `tf2_misc_dir.vpk`)
![Selector de Modelo](docs/screenshots/05-selector-modelo.png)

![Visor de Modelos 3D](docs/screenshots/05-visor-modelos-3d.png)

---

## Estado actual y qué sigue en desarrollo

### Funcional actualmente
- Gestión de proyectos `.tf2studio.json` (recientes, búsqueda, renombrado, borrado, tema Oscuro / Claro y guardado de categoría `Arma` / `Personaje`).
- Motor VDF (`.res`) sin pérdida, resolución VGUI (`pin_to_sibling` en cascada), conversión automática `PNG` → `.vtf`/`.vmt`, selector de color RGBA y exportación segura a `tf/custom/`.
- Visor 3D interactivo (`HelixToolkit.Wpf.SharpDX` + `Assimp`) con lectura directa en C# puro de directorio VPK (`tf2_misc_dir.vpk`) y decodificador de mallas reales de Source Engine (`.mdl` + `.vvd` + `.dx90.vtx` en LOD 0), además de validador Source Engine y empaquetador `.zip`.

### En desarrollo / pendientes
- Aplicar las texturas `.vtf`/`.vmt` originales del VPK sobre las mallas 3D en el visor (actualmente se muestran con sombreado sólido para inspeccionar su geometría).
- Renderizado fiel de íconos `.vtf` internos y fuentes exactas de `ClientScheme.res` dentro de *Editar en detalle*.
- Asistente **Chat IA**, **Buscar actualizaciones** en línea y empaquetado final cuando concluya la etapa de pruebas.

---

## Compilar y ejecutar pruebas

```powershell
dotnet build TF2Studio.slnx
dotnet test TF2Studio.slnx
```
