# TaskFlow
[![Build](https://github.com/andreykartashev01/TaskFlow/actions/workflows/dotnet.yml/badge.svg)](https://github.com/andreykartashev01/TaskFlow/actions)
Учебный проект: REST API для управления задачами на ASP.NET Core + SQL Server.

## Запуск
docker compose up --build

- API: http://localhost:8081
- Swagger: http://localhost:8081/swagger

## Тестирование API
Коллекция Postman лежит в репозитории: `TaskFlow.postman_collection.json`,
окружение: `TaskFlow.postman_environment.json` (импортируются через Import).

Секреты (пароль БД) задаются в `.env` — см. `.env.example`.