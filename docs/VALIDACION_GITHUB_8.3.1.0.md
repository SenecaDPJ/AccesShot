# Validación local GitHub 8.3.1.0

Preparación LUNA: candidato local, sin push ni publicación. La fuente 8.3.0.0 original se conserva en `artifacts/8.3.0.0-GitHub-release-source`.

La implementación incorpora `ProtectedJsonStore` y el flujo de `MainForm` de `artifacts/linea-8/prototypes/v5/Core`: migración al leer JSON legado, sobres DPAPI, temporales conocidos, backup con verificación, recuperación/deshacer y restauración desde copia sin reescribir el archivo de origen.

La prueba `tests/ProtectedJsonStore` cubre estado, deshacer, copias, JSON legado, sidecar y sobres alterados. Su resultado y el hash del EXE se añadirán tras compilar. DPAPI limita copias protegidas a la misma cuenta/equipo en condiciones normales.

## Resultado de esta preparación

- Compilación autónoma x64: PASS; SDK .NET `10.0.404`.
- EXE: `artifacts/AccessShot-8.3.1.0-Free-final-Windows-x64.exe`.
- SHA-256: `16dd471cf224af4e1dde0b254f693a93f64bd7b879e0c1838a788e240d932c8c`.
- `ProtectedJsonStore`: PASS (guardado/lectura DPAPI, undo, restauración entre ediciones, migración legado, temporales y rechazo de alteración).
- `FreeContract`: compila, pero el recorrido automatizado queda pendiente: la comprobación de metadatos `__AccessShotStyle` falla después de guardar (línea 118 del test). No se declara PASS visual ni de VM.
