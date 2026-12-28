#!/usr/bin/env bash
# Recorre la API de verdad, contra SQL Server. Necesita el sistema levantado con Docker Compose
# y ADMIN_EMAIL y ADMIN_PASSWORD en el entorno.
set -euo pipefail
api=http://127.0.0.1:5019
body=$(mktemp)

# expect <código esperado> <qué se comprueba> <argumentos de curl...>
expect() {
  local want=$1 what=$2 got; shift 2
  got=$(curl -s -o "$body" -w '%{http_code}' -H 'Content-Type: application/json' "$@")
  if [ "$got" != "$want" ]; then echo "FALLA  $what: esperaba $want y llegó $got"; cat "$body"; exit 1; fi
  echo "bien   $what"
}

for _ in $(seq 60); do curl -sf $api/health >/dev/null && break; sleep 2; done
expect 200 "la API y la base responden" $api/health

mail="cliente-$RANDOM@example.com"
expect 200 "un cliente se registra" $api/api/auth/register -d "{\"userName\":\"${mail%%@*}\",\"email\":\"$mail\",\"password\":\"ClienteDePrueba1\"}"
client=$(jq -r .token "$body")
expect 400 "el mismo correo no se registra dos veces" $api/api/auth/register -d "{\"userName\":\"otro$RANDOM\",\"email\":\"$mail\",\"password\":\"ClienteDePrueba1\"}"
expect 200 "el administrador entra" $api/api/auth/login -d "$(jq -n --arg e "$ADMIN_EMAIL" --arg p "$ADMIN_PASSWORD" '{email:$e,password:$p}')"
admin=$(jq -r .token "$body")

product='{"name":"Taladro percutor","description":"Taladro de 650 W con maletín","price":35000,"stock":4,"categoryId":1}'
expect 401 "sin sesión no se crean productos" $api/api/product -d "$product"
expect 403 "un cliente tampoco los crea" $api/api/product -H "Authorization: Bearer $client" -d "$product"
expect 201 "el administrador sí" $api/api/product -H "Authorization: Bearer $admin" -d "$product"
id=$(jq -r .id "$body")
expect 200 "cualquiera ve el producto" $api/api/product/$id
[ "$(jq -r .name "$body")" = "Taladro percutor" ]
expect 403 "un cliente no ve la lista de usuarios" $api/api/usermanagement/users -H "Authorization: Bearer $client"
expect 204 "el administrador borra el producto" -X DELETE $api/api/product/$id -H "Authorization: Bearer $admin"
expect 404 "y ya no está" $api/api/product/$id

for _ in 1 2 3 4 5; do expect 401 "clave equivocada" $api/api/auth/login -d "{\"email\":\"$mail\",\"password\":\"NoEsLaClave1\"}"; done
expect 401 "tras cinco fallos la cuenta se bloquea, aun con la clave buena" $api/api/auth/login -d "{\"email\":\"$mail\",\"password\":\"ClienteDePrueba1\"}"
