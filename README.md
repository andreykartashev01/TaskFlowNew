# TaskFlow

Комплекс приложений для учёта задач и телефонии: клиент, веб-API, панель администратора и SIP-телефония.

## Состав решения

| Приложение | Проект | Исполняемый файл | Назначение |
|---|---|---|---|
| Клиент | TaskFlowClient | `Client.exe` | Рабочее место пользователя: задачи, телефонная книга |
| Сервер | TaskFlowWeb | `Web.exe` | Веб-API (ASP.NET Core), база данных SQLite |
| Телефония | TaskFlowPBX | `Phone.exe` | SIP-регистрация, журнал звонков |
| Админ-панель | TaskFlowAdmin | `Admin.exe` | Управление пользователями, SIP-номерами, журнал событий |

## Требования

- Windows 10/11
- [.NET SDK 8.0 или новее](https://dotnet.microsoft.com/download)
- Visual Studio 2022 (или `dotnet` CLI) — для сборки

## Сборка и запуск

Начальные логин admin и пароль admin, после сборки.

Телефония Server 127.0.0.1:5060. И в настройках MicroSIP все 101/102/103 ... 
То есть login 101 и остальные 101. Можно поставить две версии MicroSIP с разными SIP-номерами 
(в настройках account).

1. Клонировать репозиторий: git clone https://github.com/andreykartashev01/TaskFlowNew/TaskFlow.git

2. Открыть `TaskFlow.sln` в Visual Studio и собрать решение (`Ctrl+Shift+B`),
либо собрать из командной строки: dotnet build

3. Запустить сервер: dotnet run --project TaskFlowWeb

Сервер поднимется на `http://localhost:8081`. База данных `taskflow.db`
создаётся автоматически при первом запуске.

4. Запустить клиент и админ-панель — из Visual Studio (назначить startup-проекты)
или по отдельности:

dotnet run --project TaskFlowClient 
dotnet run --project TaskFlowAdmin 
dotnet run --project TaskFlowPBX

5. Можно всё скомпилировать в 4 файла (по-проектам), в одну директорию - назовём publish. Для этого:
Из директории TaskFlow:
cd c:\<path>\TaskFlow
dotnet publish TaskFlowClient -c Release -o publish
dotnet publish TaskFlowWeb -c Release -o publish
dotnet publish TaskFlowPBX -c Release -o publish
dotnet publish TaskFlowAdmin -c Release -o publish

Будут 4 .exe файла + базы данных в отдельных файлах - сами создаются в данной директории.
Директорию можно копировать, переименовывать и т.д., ничего от этого не изменяется.

Клиент и Админ должны быть в одной директории, чтобы Admin.exe открывался из Client.exe.
Web.exe и Phone.exe - запуск в консоли. Главный файл Client.exe. Увидите!

## Порядок запуска

1. `Web.exe` — первым: клиент и админ-панель обращаются к нему по `localhost:8081`.
2. Затем клиент, админ-панель и телефония в любом порядке.

## Решение проблем

- **«Сервер недоступен» / ошибка загрузки в клиенте** — убедитесь, что TaskFlowWeb запущен и порт 8081 свободен.
- **Порт 8081 занят** — закройте предыдущий экземпляр Web.exe или смените порт в `launchSettings.json`.

## Технологии

C#, .NET, WPF, ASP.NET Core (минимальные API), Entity Framework Core + SQLite, SIP.

