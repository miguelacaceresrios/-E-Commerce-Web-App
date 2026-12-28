# Neotoma

[![CI](https://github.com/miguelacaceresrios/-E-Commerce-Web-App/actions/workflows/ci.yml/badge.svg)](https://github.com/miguelacaceresrios/-E-Commerce-Web-App/actions/workflows/ci.yml)

Sistema de alquiler de equipos en C#: herramienta, trajes, sonido o lo que un negocio preste y espere de vuelta. Reserva por fechas, guarda el depósito y cobra la mora al devolver.

> *Neotoma* es la rata cambalachera: se lleva una cosa y deja otra en su lugar.

**Stack:** .NET 10 · ASP.NET Core Identity con JWT · EF Core 10 · SQL Server 2022 · Docker Compose.

## Estado

La API está completa: catálogo, usuarios y alquiler de principio a fin. Todavía no tiene web ni cobra en línea; el pago y el depósito se reciben en el mostrador.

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
| Cualquiera | Ver el catálogo (`GET /api/product`), consultar disponibilidad por fechas, registrarse y entrar |
| Cliente | Reservar, ver y cancelar sus alquileres (`/api/rentals`) |
| Administrador | Entregar, recibir y ver los vencidos |
| Administrador | Crear, cambiar y borrar productos |
| Administrador | Gestionar usuarios: roles, bloqueos y claves (`/api/usermanagement`) |

## Reglas del alquiler

- Se cobran el primer y el último día.
- La disponibilidad es el inventario menos **el día más ocupado** del rango. Sumar todas las reservas que se cruzan daría de menos: dos que no coinciden pueden usar la misma unidad.
- Si llegan varias reservas a la vez, cada producto se bloquea hasta confirmar. Nunca se promete una unidad dos veces.
- El precio y el depósito se copian al reservar. Cambiar el catálogo no toca lo ya acordado.
- Lo que está vencido y no ha vuelto sigue ocupado.
- Cada día tarde cuesta lo mismo que un día de alquiler. La mora y los daños salen del depósito; si no alcanza, se muestra lo que falta.
- Un producto con historia no se borra.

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
