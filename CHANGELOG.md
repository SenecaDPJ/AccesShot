# AccesShot — Cambios

## 8.3.1.0 — 2026-12-02

- EXE autónomo para Windows 11 x64 con opción de instalación para el usuario.
- Interfaz de la línea 8 y edición FREE con desbloqueo a FREEMIUM mediante código firmado por instalación.
- FREEMIUM incluye modo NEO, escritorio extendido y personalización básica del color.
- Protección DPAPI para el estado, el registro de deshacer y las copias nuevas, con importación de JSON legado.

## 3.0 — 2026-11-08
- Selector de idioma español/inglés en la barra superior, entre MODOS y OPCIONES; la bandera indica el idioma activo.
- Español es el idioma predeterminado. La elección manual se guarda en `%APPDATA%\AccessShot\language.json`.
- Traducción al inglés de la interfaz, cuadros de diálogo, menús, confirmaciones y buscador de aplicaciones de Windows.
- Los ejemplos incluidos se muestran en el idioma elegido; los nombres y destinos personalizados se conservan.
- Añade `scripts/Build-3.0.ps1` para preparar el paquete portátil sobre la base verificada 2.16.
- El paquete portable autocontenido para Windows 11 x64 incluye el runtime, el lanzador y los avisos de licencia.
- Publicación de la release `v3.0`; las releases 2.12 a 2.16 se conservan.

## 2.16 — 2026-10-27
- Reubica el aviso de objetos fuera de la vista en la zona superior del lienzo, sin cubrir la firma.
- Restaura el icono de AccesShot en la ventana y la barra de tareas.
- Sustituye los ejemplos iniciales por el JSON facilitado por el autor; solo se aplica a perfiles nuevos y conserva las configuraciones existentes.

## 2.15 — 2026-10-27

- Giro en cuartos de vuelta con texto legible y etiquetas verticales.
- Selección rectangular, Ctrl + clic y movimiento de grupos.
- Confirmación detallada de borrado colectivo y recuperación de la última edición.
- Opciones con Ctrl + O y copias JSON con restauración.
- README de `main` y flujo de publicación sincronizados con la release 2.15.


## 2.14 — 2026-10-27

- Corregida la reflexión del selector de apps modernas, compatible con el nombre del campo del núcleo recuperado.
- Añadida prueba de integración de `WindowsAppsPicker.Attach` y conservadas las pruebas de diseño inicial y persistencia.


## 2.13 — 2026-10-27

- Disposición pública de ejemplo en perfiles nuevos; etiqueta y URL fuera de la vista inicial reducidas a 90 × 50 para conservar el aviso sin agrandar innecesariamente el área desplazable.
- Los datos y disposiciones de usuarios existentes permanecen intactos.
- Núcleo reconstruido desde fuentes recuperadas y adaptadas, con .NET 8 y runtime portátil incluido.

## 2.12 — 2026-10-27

Versión probada y aprobada por David De Prado. Primera publicación preparada para el nuevo repo privado AccesShot.

- Buscador de aplicaciones de Windows con filtros para Fotos, Recortes, Enlace móvil y WhatsApp.
- Identificador de app y apertura mediante AppsFolder; conserva selección de ejecutables.

## 2.11

Formas y paletas por tipo de objeto, flecha para URL, propiedad persistente de colores predeterminados y sobrevuelo personalizable.

## 2.10

Ejecutable de inicio en la raíz y carpeta Aplicacion.

## 2.9

Cuatro operaciones de orden de capas, con persistencia. Aprobada.

## 2.8

Recorte del contorno para eliminar rectángulos negros al superponer. Aprobada.

## 2.7

Confirmación del botón GitHub. Aprobada y preservada como _OPERATIVO_v777.

## 2.5

Banner inferior de firma y GitHub. Aprobada.

## 2.3

Notificación de objetos fuera de vista situada arriba. Aprobada.

Las 2.4 y 2.6 fueron rechazadas y no son bases estables de publicación.
