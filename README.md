# CalculoDiametros

Proyecto .NET (C#) que procesa un JSON con detecciones (coordenadas y radios) y una imagen, calcula diámetros en centímetros, genera un JSON de resultados (`resultado_trozos.json`) y una imagen anotada (`imagen_resultado.jpg`).

Este fork fue actualizado para usar SixLabors.ImageSharp en lugar de System.Drawing para ser multiplataforma.

Requisitos
- .NET 9 SDK (o compatible con TargetFramework en el `.csproj`).
- Git (para clonar) — opcional.

Cómo ejecutar (rápido)
```bash
# clonar (si aplica)
# git clone <repo-url>
cd /ruta/al/proyecto/CalculoDiametros

# restaurar y compilar
dotnet restore
dotnet build -c Debug

# ejecutar
dotnet run --project . -c Debug
# o ejecutar el binario
./bin/Debug/net9.0/CalculoDiametros

# revisar salidas
ls -l resultado_trozos.json imagen_resultado.jpg
cat resultado_trozos.json
open imagen_resultado.jpg
```

Archivos importantes
- `Program.cs`: lógica principal.
- `CalculoDiametros.csproj`: dependencias NuGet (ImageSharp, ImageSharp.Drawing, Fonts, Newtonsoft.Json).
- `27355-B1_i0247.json` y `27355-B1.jpg`: archivos de entrada (deben ubicarse en la raíz del proyecto o actualizar `Configuracion`).

Cómo contribuir (sugerido)
- Haz un fork o clona el repo.
- Crea una rama para tu mejora: `git checkout -b feat/mi-mejora`.
- Haz commits claros y pequeños.
- Envía un pull request describiendo el cambio.

Ideas de mejoras
- Usar medición precisa de texto (TextMeasurer) para centrar las etiquetas.
- Añadir tests unitarios para la lógica de cálculo de diámetros.
- Añadir parámetros por línea de comandos para rutas y opciones visuales.
- Reemplazar la estimación de `par menor` por redondeo configurable.

Contacto
- Añade un archivo ISSUE cuando algo falle o si tienes una mejora.

Licencia
- Añade la licencia que prefieras (MIT/Apache/BSD) en `LICENSE`.

## Nota sobre ImageSharp

- Se ha fijado temporalmente la dependencia `SixLabors.ImageSharp` a la versión `2.1.5` (junto con `SixLabors.ImageSharp.Drawing` 1.0.0 y `SixLabors.Fonts` 1.0.0) para mantener compatibilidad con el código y resolver un conflicto de downgrade de paquetes.
- NuGet puede mostrar advertencias (NU1902/NU1903) relacionadas con vulnerabilidades conocidas en esa versión. Si el proyecto se usa en producción o en entornos sensibles, revisa las advisories y actualiza a una versión parcheada cuando esté disponible.

Cómo comprobar y actualizar:
1. Revisar las advisories citadas en la salida de `dotnet restore` (contienen enlaces a los avisos de seguridad).
2. Ver versiones disponibles y paquetes desactualizados:

```bash
dotnet list package --outdated
```

3. Actualizar la versión en `CalculoDiametros.csproj` y ejecutar:

```bash
dotnet restore
dotnet build -c Debug
```

Si quieres, puedo buscar y proponer una versión segura para actualizar y aplicarla.
