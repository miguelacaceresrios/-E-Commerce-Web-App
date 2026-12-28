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

product='{"name":"Taladro percutor","description":"Taladro de 650 W con maletín","price":35000,"depositPerUnit":100000,"stock":4,"categoryId":1}'
expect 401 "sin sesión no se crean productos" $api/api/product -d "$product"
expect 403 "un cliente tampoco los crea" $api/api/product -H "Authorization: Bearer $client" -d "$product"
expect 201 "el administrador sí" $api/api/product -H "Authorization: Bearer $admin" -d "$product"
id=$(jq -r .id "$body")
expect 200 "cualquiera ve el producto" $api/api/product/$id
[ "$(jq -r .name "$body")" = "Taladro percutor" ]
expect 403 "un cliente no ve la lista de usuarios" $api/api/usermanagement/users -H "Authorization: Bearer $client"

# --- Alquiler ---
today=$(TZ=America/Bogota date +%F)
day() { date -d "$today $1 day" +%F; }
is() { local got; got=$(jq -r "$2 | if type == \"number\" then . * 1 else . end" "$body"); if [ "$got" != "$3" ]; then echo "FALLA  $1: esperaba $3 y llegó $got"; cat "$body"; exit 1; fi; echo "bien   $1"; }
rental() { jq -n --arg s "$1" --arg e "$2" --argjson q "$3" --argjson p "$id" '{start:$s,end:$e,lines:[{productId:$p,quantity:$q}]}'; }

expect 400 "no se reserva en el pasado" $api/api/rentals -H "Authorization: Bearer $client" -d "$(rental "$(day -1)" "$today" 1)"
expect 401 "sin sesión no se reserva" $api/api/rentals -d "$(rental "$today" "$(day 2)" 1)"

# Ocho clientes piden una unidad en el mismo instante y solo hay cuatro.
out=$(mktemp -d)
for n in $(seq 8); do
  curl -s -o /dev/null -w '%{http_code}\n' -H 'Content-Type: application/json' -H "Authorization: Bearer $client" \
    $api/api/rentals -d "$(rental "$(day 10)" "$(day 12)" 1)" > "$out/$n" &
done
wait
made=$(cat "$out"/* | grep -c 201 || true); full=$(cat "$out"/* | grep -c 409 || true)
[ "$made/$full" = 4/4 ] || { echo "FALLA  ocho reservas a la vez: $made aceptadas y $full rechazadas"; exit 1; }
echo "bien   ocho reservas a la vez de cuatro unidades: cuatro entran y cuatro se rechazan"
expect 200 "disponibilidad" "$api/api/rentals/availability?productId=$id&start=$(day 12)&end=$(day 14)"
is "el último día sigue ocupado" .available 0
expect 200 "disponibilidad" "$api/api/rentals/availability?productId=$id&start=$(day 13)&end=$(day 14)"
is "al día siguiente está libre" .available 4

expect 201 "un cliente alquila dos por tres días" $api/api/rentals -H "Authorization: Bearer $client" -d "$(rental "$today" "$(day 2)" 2)"
is "el total cobra los tres días" .total 210000
is "el depósito queda por separado" .deposit 200000
r=$(jq -r .id "$body")
expect 200 "el administrador sube el precio" -X PUT $api/api/product/$id -H "Authorization: Bearer $admin" -d "${product/35000/99000}"
expect 200 "el cliente ve su alquiler" $api/api/rentals/$r -H "Authorization: Bearer $client"
is "y conserva el precio acordado" .total 210000

other="otro-$RANDOM@example.com"
expect 200 "entra otro cliente" $api/api/auth/register -d "{\"userName\":\"${other%%@*}\",\"email\":\"$other\",\"password\":\"ClienteDePrueba1\"}"
stranger=$(jq -r .token "$body")
expect 404 "otro cliente no ve ese alquiler" $api/api/rentals/$r -H "Authorization: Bearer $stranger"
expect 404 "ni puede cancelarlo" -X POST $api/api/rentals/$r/cancel -H "Authorization: Bearer $stranger"
expect 403 "un cliente no registra la entrega" -X POST $api/api/rentals/$r/pickup -H "Authorization: Bearer $client"
expect 409 "no se devuelve lo que no salió" $api/api/rentals/$r/return -H "Authorization: Bearer $admin" -d '{"damageCharge":0}'
expect 200 "el administrador entrega el equipo" -X POST $api/api/rentals/$r/pickup -H "Authorization: Bearer $admin"
expect 409 "ya entregado no se cancela" -X POST $api/api/rentals/$r/cancel -H "Authorization: Bearer $client"

# Se corren las fechas en la base para que el alquiler quede dos días vencido.
docker compose exec -T db sh -c "/opt/mssql-tools18/bin/sqlcmd -C -b -d Neotoma -S localhost -U sa -P \"\$MSSQL_SA_PASSWORD\" -Q \"UPDATE Rentals SET Start='$(day -4)', [End]='$(day -2)', PickedUpOn='$(day -4)' WHERE Id=$r\"" >/dev/null
expect 200 "aparece entre los vencidos" "$api/api/rentals?overdue=true" -H "Authorization: Bearer $admin"
is "y es ese" "map(select(.id==$r))|length" 1
expect 200 "disponibilidad" "$api/api/rentals/availability?productId=$id&start=$today&end=$today"
is "lo que no ha vuelto sigue ocupado" .available 2
expect 200 "lo devuelven con un daño" $api/api/rentals/$r/return -H "Authorization: Bearer $admin" -d '{"damageCharge":50000,"note":"Mandril roto"}'
is "dos días de mora" .settlement.lateFee 140000
is "del depósito vuelve lo que queda" .settlement.refund 10000
expect 409 "no se devuelve dos veces" $api/api/rentals/$r/return -H "Authorization: Bearer $admin" -d '{"damageCharge":0}'

expect 409 "un producto con alquileres no se borra" -X DELETE $api/api/product/$id -H "Authorization: Bearer $admin"
expect 201 "otro producto sin historia" $api/api/product -H "Authorization: Bearer $admin" -d "$product"
id=$(jq -r .id "$body")
expect 204 "sí se borra" -X DELETE $api/api/product/$id -H "Authorization: Bearer $admin"
expect 404 "y ya no está" $api/api/product/$id

for _ in 1 2 3 4 5; do expect 401 "clave equivocada" $api/api/auth/login -d "{\"email\":\"$mail\",\"password\":\"NoEsLaClave1\"}"; done
expect 401 "tras cinco fallos la cuenta se bloquea, aun con la clave buena" $api/api/auth/login -d "{\"email\":\"$mail\",\"password\":\"ClienteDePrueba1\"}"
