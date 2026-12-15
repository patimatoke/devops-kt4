# КТ 4. Docker Compose: API + PostgreSQL

Мини-магазин на .NET 8 и PostgreSQL 16. Поля товара: `name` и `inStock`.

## Запуск

```bash
docker compose up -d --build --wait
docker compose ps
curl -fsS http://localhost:8080/health
```

Команда `--wait` ждёт успешного ответа от API. Контейнер может перейти в состояние
`Started` раньше, чем приложение начнёт принимать HTTP-запросы.

## CRUD

```bash
api=http://localhost:8080
created=$(curl -fsS "$api/products" -H 'Content-Type: application/json' -d '{"name":"Ноутбук","inStock":false}')
printf '%s\n' "$created"
id=$(printf '%s\n' "$created" | python3 -c 'import json,sys; print(json.load(sys.stdin)["id"])')
curl -fsS "$api/products"; printf '\n'
curl -fsS "$api/products/$id"; printf '\n'
curl -fsS -X PUT "$api/products/$id" -H 'Content-Type: application/json' -d '{"name":"Ноутбук","inStock":true}'; printf '\n'
```

## Сохранение данных после пересоздания контейнеров

```bash
docker compose down
docker compose up -d --wait
curl -fsS "$api/products/$id"; printf '\n'
docker compose exec db psql -U postgres -d app -c 'SELECT id, name, in_stock FROM products ORDER BY id;'
curl -i -X DELETE "$api/products/$id"
```

До удаления GET должен вернуть тот же товар со статусом `"inStock":true`. DELETE
возвращает `204 No Content`.

## Скриншоты

- [Состояние контейнеров](screenshots/01-ps.jpg)
- [Проверка CRUD](screenshots/02-crud.jpg)
- [Проверка после пересоздания](screenshots/03-restart.jpg)
- [Логи API](screenshots/04-logs.jpg)
