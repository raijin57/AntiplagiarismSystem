# AntiPlag - Система проверки на плагиат

Микросервисная система для проверки студенческих работ на плагиат.

## Архитектура

Система состоит из трех микросервисов:

1. **FileStoringService** - хранение и управление файлами работ
2. **FileAnalysisService** - анализ работ и определение плагиата
3. **ApiGateway** - центральный шлюз для всех запросов

## Быстрый старт

### 1. Настройка PostgreSQL через Docker

```bash
./setup-postgres.sh
```

### 2. Запуск сервисов

**Вариант A: Через Docker Compose (все сервисы)**
```bash
docker compose up --build
```

**Вариант B: Локально (для разработки)**
```bash
# Автоматический запуск всех сервисов
./run-local.sh

# Или вручную в трех терминалах:
cd FileStoringService && dotnet run --urls "http://localhost:8080"
cd FileAnalysisService && dotnet run --urls "http://localhost:8081"
cd ApiGateway && dotnet run --urls "http://localhost:5000"
```

### 3. Проверка работоспособности

Откройте в браузере:
- **ApiGateway**: http://localhost:5000/swagger
- **FileStoringService**: http://localhost:8080/swagger
- **FileAnalysisService**: http://localhost:8081/swagger

## API Endpoints

### Через ApiGateway (рекомендуется)

- `POST /api/works` — загрузка работы
  ```bash
  curl -X POST "http://localhost:5000/api/works" \
    -F "file=@work.txt" \
    -F "studentName=Иванов Иван" \
    -F "assignmentId=Assignment-1"
  ```
- `GET /api/works/{workId}` — получение информации о работе
- `GET /api/works/{workId}/reports` — отчеты по работе
- `GET /api/works/{workId}/wordcloud` — облако слов (PNG) последнего отчета

## Алгоритм определения плагиата
Система автоматически запускает анализ при загрузке файла и сравнивает его с ранее загруженными по тому же заданию:
- В БД фиксируются `studentName`, `assignmentId`, `SubmittedAt`, `FileName` и сам файл (PostgreSQL).
- Для каждой новой работы создается отчет со статусом `Pending`, далее асинхронно завершается в `Completed` или `Failed`.
- Плагиат определяется, если найдена более ранняя сдача другого студента:
  - Хеши файлов совпадают **или**
  - Jaccard‑похожесть по словам > 0.9.
В отчет сохраняется список совпавших работ (`MatchedFiles`).

## Архитектура (кратко)
- **ApiGateway** — публичное API, маршрутизация и агрегация; общается с двумя сервисами по HTTP.
- **FileStoringService** — хранение файлов и метаданных в PostgreSQL (`filedb`).
- **FileAnalysisService** — анализ текстов, хранение отчетов в PostgreSQL (`analysisdb`), вызовы в FileStoringService для получения файлов.
- Синхронное взаимодействие: HTTP-запросы через `HttpClientFactory`, JSON‑контракты.
- Контейнеры: `postgres`, `filestoringservice`, `fileanalysisservice`, `apigateway` (см. `docker-compose.yml`).

## Технические сценарии (пользовательские флоу)
1) **Загрузка работы (студент)**  
   Клиент → ApiGateway `POST /api/works` (multipart) → FileStoringService `POST /api/file/upload` → ApiGateway читает файл `GET /api/file/{workId}/download` → ApiGateway дергает FileAnalysisService `POST /api/analysis/analyze`.
2) **Получение отчета (преподаватель)**  
   Клиент → ApiGateway `GET /api/works/{workId}/reports` → FileAnalysisService `GET /api/analysis/works/{workId}/reports`.
3) **Облако слов**  
   Клиент → ApiGateway `GET /api/works/{workId}/wordcloud` → FileAnalysisService `GET /api/analysis/works/{workId}/wordcloud` (PNG).
4) **Прямая работа с файловым сервисом**  
   `POST /api/file/upload`, `GET /api/file/{id}`, `GET /api/file/{id}/download`, `GET /api/file/assignment/{assignmentId}`.
5) **Прямая работа с анализом**  
   `POST /api/analysis/analyze`, `GET /api/analysis/works/{id}/reports`, `GET /api/analysis/works/{id}/report`, `GET /api/analysis/works/{id}/wordcloud`.
6) **Отказы сервисов**  
   При недоступности зависимых сервисов ApiGateway возвращает `503`; в анализе отчёт помечается `Failed`.

## Выполнение требований (КПО-ДЗ-3.pdf)
- Студент может отправить работу: `POST /api/works` (multipart/form-data) через ApiGateway.
- Хранение в СУБД: FileStoringService пишет метаданные и файл в PostgreSQL (`filedb`).
- Автоматический запуск анализа: ApiGateway после загрузки дергает FileAnalysisService `/api/analysis/analyze`.
- Преподаватель может запросить аналитику: `GET /api/works/{workId}/reports` через ApiGateway (агрегирует из FileAnalysisService).
- Микросервисы: FileStoringService, FileAnalysisService, ApiGateway.
- Контейнеризация: Dockerfile для каждого сервиса, `docker-compose.yml` поднимает все вместе с PostgreSQL.
- Swagger доступен на портах 5000/8080/8081 (для тестов Postman можно использовать скрипт `test-api.sh`).
- Обработка падений сервисов: ApiGateway возвращает 503, если FileStoringService или FileAnalysisService недоступны; анализ помечается `Failed` при исключениях, не блокируя систему.

## Swagger
- `http://localhost:5000/swagger` (ApiGateway)
- `http://localhost:8080/swagger` (FileStoringService)
- `http://localhost:8081/swagger` (FileAnalysisService)
- В ApiGateway доступны все основные операции, включая `GET /api/works/{workId}/wordcloud`.

## Управление PostgreSQL

```bash
# Остановить
docker stop postgres-antplag

# Запустить
docker start postgres-antplag

# Просмотр логов
docker logs postgres-antplag

# Подключиться к БД
docker exec -it postgres-antplag psql -U postgres
```

## Документация

- **BUILD.md** - Подробная инструкция по сборке
- **QUICKSTART.md** - Быстрый старт
- **test-api.sh** - Скрипт для тестирования API

## Технологии

- .NET 9.0
- ASP.NET Core
- PostgreSQL 13
- Docker & Docker Compose
- Entity Framework Core

