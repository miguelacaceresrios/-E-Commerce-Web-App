# Neotoma

[![CI](https://github.com/miguelacaceresrios/-E-Commerce-Web-App/actions/workflows/ci.yml/badge.svg)](https://github.com/miguelacaceresrios/-E-Commerce-Web-App/actions/workflows/ci.yml)

API de catálogo y usuarios en C#, base de un sistema de alquiler de equipos: herramienta, trajes, sonido o lo que un negocio preste y espere de vuelta.

> *Neotoma* es la rata cambalachera: se lleva una cosa y deja otra en su lugar.

**Stack:** .NET 10 · ASP.NET Core Identity con JWT · EF Core 10 · SQL Server 2022 · Docker Compose.

## Estado

Funcionan el catálogo, el registro, el inicio de sesión y la administración de usuarios. El alquiler (fechas, depósitos y devoluciones) y la web todavía no existen: son lo siguiente.

## Levantarlo

```bash
cp .env.example .env     # define las claves; el archivo explica cada una
docker compose up -d --build
curl http://localhost:5019/health
```

La primera vez crea la base y el administrador con `ADMIN_EMAIL` y `ADMIN_PASSWORD`. No hay claves por defecto: si falta una, no arranca.

## Qué hace

| Quién | Puede |
| --- | --- |
| Cualquiera | Ver el catálogo (`GET /api/product`), registrarse y entrar (`/api/auth`) |
| Administrador | Crear, cambiar y borrar productos |
| Administrador | Gestionar usuarios: roles, bloqueos y claves (`/api/usermanagement`) |

Cinco claves equivocadas bloquean la cuenta diez minutos.

## Pruebas

```bash
dotnet test Neotoma.slnx     # servicios

# La API completa contra SQL Server, con el sistema levantado
set -a; . ./.env; set +a
tests/smoke.sh
```

El CI corre las dos en cada push. La segunda existe porque las pruebas con la base en memoria pasaban y aun así el programa no arrancaba: EF veía un modelo distinto cada vez, y eso solo se nota al aplicar las migraciones.

## Historia

Empezó como Celestilo, una tienda en línea hecha para un cliente. Con aportes de [0CrazyLove](https://github.com/0CrazyLove).

## Licencia

[MIT](LICENSE) © 2025 Miguel Ángel Cáceres Ríos
