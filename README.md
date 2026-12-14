# Software ASO

Sistema de gestión para una empresa de cosecha mecanizada y transporte de caña de azúcar (zafra).

## Requisitos

- [.NET 8 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/8.0)
- Windows 10/11

## Ejecutar

```bash
cd ASO.Desktop
dotnet run
```

O abrir `ASO.slnx` en Visual Studio 2022.

La base de datos es un archivo **SQL Server LocalDB** (`ASO.Desktop/App_Data/ASO.mdf`), no un
servidor aparte: no hace falta configurar nada para arrancar. Hace falta tener **LocalDB**
instalado (viene con Visual Studio; si no, se instala aparte con el instalador liviano
"SqlLocalDB.msi" de SQL Server Express). La primera vez, aplica el esquema:

```bash
cd ASO.Desktop
dotnet ef database update
```

Esto crea `App_Data/ASO.mdf` (no se sube al repo — cada máquina tiene el suyo, ver
`.gitignore`). En el primer arranque contra una base sin usuarios, la aplicación pide el nombre
del núcleo y crea el usuario desarrollador. No hay usuarios ni contraseñas por defecto.

Si en cambio quieres apuntar a un SQL Server real (compartido o remoto) en vez de tu LocalDB
local, copia `ASO.Desktop/appsettings.local.example.json` como `appsettings.local.json` y pon ahí
tu cadena de conexión — no se sube al repo, así que cada quien puede tener la suya.

## Bitácora y respaldos en una instalación local

- **Administración → Bitácora** muestra los cambios del núcleo activo al Administrador de núcleo y al Desarrollador. Registra las escrituras desde que se actualiza el esquema.
- **Administración → Respaldos** permite al Desarrollador generar una copia completa de LocalDB y consultar el historial. Por defecto, las últimas 14 copias verificadas quedan en `%LocalAppData%\ASO\Respaldos`. La clave `Respaldos:Carpeta` de `%LocalAppData%\ASO\appsettings.local.json` permite cambiar el destino. Usa una carpeta privada accesible por la cuenta de Windows propietaria de LocalDB.
- En la PC del cliente, abre ASO con esa cuenta de Windows para inicializar LocalDB y actualizar el esquema. Comprueba primero **Respaldar ahora**. Después ejecuta el siguiente script desde la misma cuenta para registrar la tarea diaria de las 18:00. Windows solicitará su contraseña y podrá ejecutar la tarea con ASO y la sesión de Windows cerrados. La tarea se repone al encender el equipo si se perdió la hora.

  ```powershell
  .\scripts\Registrar-RespaldoDiario.ps1
  ```

- Ejecuta la tarea una vez desde el Programador de tareas y confirma el resultado en la aplicación. Si falla antes de poder escribir el historial, revisa `%LocalAppData%\ASO\respaldos.log` y el resultado de la tarea. Si cambia la contraseña de Windows, registra nuevamente la tarea. El comando `ASO.Desktop.exe --respaldar` devuelve 0 tras verificar la copia o encontrar la programada de hoy, 1 ante un fallo y 2 si ya hay otra en curso.
- En SQL Server Management Studio, restaura el primer `.bak` con un **nombre nuevo** y reubica sus archivos a rutas de prueba. Comprueba allí registros conocidos del cliente. Conserva una copia protegida fuera de la PC. El respaldo se restaura en SQL Server y sirve como origen para una futura importación a PostgreSQL.

## Publicar una versión (Velopack)

El instalador y las actualizaciones automáticas van con [Velopack](https://velopack.io)
(`dotnet tool install -g vpk`). Desde la raíz del repo, subiendo antes `<Version>` en
`ASO.Desktop/ASO.Desktop.csproj`:

```bash
dotnet publish ASO.Desktop -c Release -r win-x64 --self-contained true -o publish
vpk download github --repoUrl https://github.com/sergioPerez2914/ASO_SOFTWARE_BASE -o Releases  # solo desde la 2.ª versión: deja que se generen deltas
vpk pack -u SoftwareASO -v <versión> -p publish -e ASO.Desktop.exe --packTitle "Software ASO" --packAuthors ASO -i ASO.Desktop/Assets/Logo/aso.ico -o Releases
vpk upload github --repoUrl https://github.com/sergioPerez2914/ASO_SOFTWARE_BASE -o Releases --publish --releaseName "<versión>" --tag v<versión> --token <token>
```

Se reparte `Releases/SoftwareASO-win-Setup.exe`. Instalada, la app vive en
`%LocalAppData%\SoftwareASO`, busca versiones nuevas en los Releases de GitHub después del login y
guarda lo de la máquina (`App_Data` y `appsettings.local.json`) en `%LocalAppData%\ASO`, fuera de
lo que reemplaza cada actualización. La máquina destino necesita **LocalDB** igual que en
desarrollo, salvo que `appsettings.local.json` apunte a otro SQL Server.

## Estructura

```
ASO/
├── ASO.slnx
└── ASO.Desktop/          # Aplicación WPF (MVVM ligero)
    ├── Models/           # Entidades del dominio
    ├── Services/         # Servicios de dominio, sesión/permisos y contratos de datos
    ├── ViewModels/       # Lógica de presentación
    ├── Views/            # Pantallas y editores
    ├── Navigation/       # Catálogo de módulos y submódulos (fuente única)
    ├── Configuration/    # Configuración y composición de fuentes de datos
    ├── BD/               # EF Core / SQL Server (DbContext + fuentes Sql…)
    ├── Migrations/       # Migraciones EF Core
    ├── Controls/         # Sidebar y componentes reutilizables
    └── Styles/           # Paleta y estilos
```

## Módulos

| Módulo | Submódulos |
|---|---|
| Operaciones | Registro de Operación · Seguimiento · Fincas |
| Flota | Gestión de Flota · Mantenimiento · Telemetría |
| Inventario | Repuestos · Combustible · Producto · Compras |
| Nómina | Liquidaciones · Empleados · Gestión de Horarios |
| Finanzas | Cuentas por Cobrar · Cuentas por Pagar · Tarifas · Banco |

Más cuatro secciones fijas según el rol: **Inicio**, **Peticiones**, **Administración** (usuarios
y permisos) y **Configuración**, esta última anclada al pie del menú lateral: tema claro/oscuro,
escala de la interfaz, cambio de la propia contraseña y las preferencias de la máquina. Se guardan
en `%AppData%\ASO\ajustes.json`, no en la base de datos.

## Roles

| Rol | Qué puede |
|---|---|
| **Remesero** | Lo del día a día en campo: remesas, seguimiento, flota, mantenimiento, horarios y combustible. Lo sensible (anular, recepción, alta de flota, recarga de cisterna) lo **solicita** al administrador |
| **Almacenista** | El depósito: Inventario entero y el otro extremo de Compras — atiende las requisiciones, cotiza, arma la orden y recibe la mercancía. **Aprobar el gasto no es suyo**. En la bandeja resuelve solo las peticiones de su dominio |
| **Administrador de núcleo** | Todo en el núcleo, incluidos los usuarios y la bandeja de peticiones |
| **Desarrollador** | Todo, y es el único que puede crear otros usuarios Desarrollador |

**Un solo núcleo trabaja por instalación.** Ningún formulario pregunta a qué núcleo pertenece algo:
se estampa el C.O.D del núcleo instalado. Un núcleo tiene muchas **fincas**, y cada finca sus lotes
y tablones.

## Estado del proyecto

**Flota · Telemetría** reúne lecturas de campo, vales confirmados y mantenimientos por activo. Las entidades de dominio
persisten en SQL Server (EF Core Migrations) y los datos están aislados por núcleo. La matriz de
roles y permisos está conectada: los comandos que piden un permiso ahora lo exigen de verdad.

**Finanzas · Banco** es un libro interno de entradas y salidas: no se conecta con ningún banco. Los
cobros, los pagos a proveedores y los pagos de nómina bajan solos al libro al registrarlos en su
documento; lo que no tiene documento (comisiones, retiros, aportes) se teclea allí. Cada cuenta
lleva su saldo inicial y cada movimiento se puede marcar como conciliado al aparecer en el
extracto.

Pendiente:

- La autorización se comprueba en la interfaz, no dentro de los servicios de dominio.
- Reglas de negocio de Nómina y Finanzas pendientes de confirmación (tarifario, formatos y turnos
  reales). Están marcadas en el código con `// PROVISIONAL:`.
