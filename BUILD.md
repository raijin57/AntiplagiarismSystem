# Инструкция по ручной сборке проекта AntiPlag

## Предварительные требования

1. **.NET 9.0 SDK** - установите с [официального сайта](https://dotnet.microsoft.com/download)
2. **PostgreSQL 13+** - установите PostgreSQL локально или используйте Docker
3. **Git** (опционально)

## Кратко об архитектуре

- `FileStoringService` — принимает и хранит присланные работы, отдает метаданные/файлы.
- `FileAnalysisService` — хранит отчеты и проводит проверку, запрашивая файлы из FileStoringService.
- `ApiGateway` — единая точка входа: принимает загрузку, дергает FileStoringService и стартует анализ в FileAnalysisService, отдает отчеты и сведения о работе.

## Алгоритм определения плагиата

1. Сервис анализа получает файл и сохраняет черновой отчет со статусом `Pending`.
2. Для каждой более ранней сдачи того же `assignmentId` запрашиваются файлы из FileStoringService.
3. Содержимое файлов нормализуется (UTF-8, нижний регистр) и считается простой хеш.
4. Плагиат фиксируется, если:
   - совпал хеш, **или**
   - коэффициент схожести по общим словам > 0.9.
5. При нахождении совпадений в отчет добавляются сведения о работах с совпадениями, статус переводится в `Completed`, иначе остается без совпадений.
6. Ошибки сети/БД приводят к статусу `Failed`, но не «проваливают» вызов шлюза.

## Технические сценарии обмена

- **Загрузка работы:** клиент → ApiGateway (`POST /api/works`) → FileStoringService (`/api/file/upload`) → ApiGateway запрашивает файл назад (`/download`) и асинхронно стартует анализ в FileAnalysisService (`/api/analysis/analyze`).
- **Получение отчетов:** клиент → ApiGateway (`GET /api/works/{id}/reports`) → FileAnalysisService (`/api/analysis/works/{id}/reports`).
- **Получение сведений о работе:** клиент → ApiGateway (`GET /api/works/{id}`) → FileStoringService (`/api/file/{id}`).
- **Облако слов (PNG):** клиент → ApiGateway (`GET /api/works/{id}/wordcloud`) → FileAnalysisService (`/api/analysis/works/{id}/wordcloud`).

## Шаг 1: Настройка базы данных через Docker

### Рекомендуемый способ: Через скрипт

```bash
# Запустите скрипт настройки PostgreSQL
./setup-postgres.sh
```

Скрипт автоматически:
- Создаст и запустит контейнер PostgreSQL (если его нет)
- Создаст необходимые базы данных (filedb и analysisdb)
- Проверит, что все работает корректно

### Альтернативный способ: Вручную

```bash
# Запуск PostgreSQL контейнера
docker run --name postgres-antplag \
  -e POSTGRES_PASSWORD=mysecretpassword \
  -e POSTGRES_USER=postgres \
  -p 5432:5432 \
  -d postgres:13

# Ожидание запуска PostgreSQL (5-10 секунд)
sleep 5

# Создание баз данных
docker exec -it postgres-antplag psql -U postgres -c "CREATE DATABASE filedb;"
docker exec -it postgres-antplag psql -U postgres -c "CREATE DATABASE analysisdb;"
```

### Управление контейнером PostgreSQL

```bash
# Остановить контейнер
docker stop postgres-antplag

# Запустить контейнер
docker start postgres-antplag

# Просмотр логов
docker logs postgres-antplag

# Подключение к PostgreSQL
docker exec -it postgres-antplag psql -U postgres

# Удалить контейнер (если нужно начать заново)
docker rm -f postgres-antplag
```

## Шаг 2: Обновление строк подключения

Для локального запуска обновите строки подключения в `appsettings.json`:

**FileStoringService/appsettings.json:**
```json
{
  "ConnectionStrings": {
    "DefaultConnection": "Host=localhost;Port=5432;Database=filedb;Username=postgres;Password=mysecretpassword;"
  }
}
```

**FileAnalysisService/appsettings.json:**
```json
{
  "ConnectionStrings": {
    "DefaultConnection": "Host=localhost;Port=5432;Database=analysisdb;Username=postgres;Password=mysecretpassword;"
  },
  "FileStoringService": {
    "BaseUrl": "http://localhost:8080"
  }
}
```

**ApiGateway/appsettings.json:**
```json
{
  "FileStoringService": {
    "BaseUrl": "http://localhost:8080"
  },
  "FileAnalysisService": {
    "BaseUrl": "http://localhost:8081"
  }
}
```

## Шаг 3: Восстановление зависимостей

Откройте терминал в корне проекта и выполните:

```bash
# Восстановление всех зависимостей
dotnet restore PlagiarismSystem.sln
```

Или для каждого проекта отдельно:

```bash
cd FileStoringService
dotnet restore

cd ../FileAnalysisService
dotnet restore

cd ../ApiGateway
dotnet restore
```

## Шаг 4: Сборка проектов

### Сборка всего решения:

```bash
dotnet build PlagiarismSystem.sln -c Release
```

### Или сборка каждого проекта отдельно:

```bash
# FileStoringService
cd FileStoringService
dotnet build -c Release

# FileAnalysisService
cd ../FileAnalysisService
dotnet build -c Release

# ApiGateway
cd ../ApiGateway
dotnet build -c Release
```

## Шаг 5: Запуск сервисов

Откройте **три отдельных терминала** для каждого сервиса:

### Терминал 1: FileStoringService
```bash
cd FileStoringService
dotnet run --urls "http://localhost:8080"
```

### Терминал 2: FileAnalysisService
```bash
cd FileAnalysisService
dotnet run --urls "http://localhost:8081"
```

### Терминал 3: ApiGateway
```bash
cd ApiGateway
dotnet run --urls "http://localhost:5000"
```

## Шаг 6: Проверка работоспособности

### Проверка через Swagger UI:

1. **FileStoringService**: http://localhost:8080/swagger
2. **FileAnalysisService**: http://localhost:8081/swagger
3. **ApiGateway**: http://localhost:5000/swagger

### Проверка через curl:

```bash
# Проверка FileStoringService
curl http://localhost:8080/swagger

# Проверка FileAnalysisService
curl http://localhost:8081/swagger

# Проверка ApiGateway
curl http://localhost:5000/swagger
```

## Шаг 7: Тестирование API

### Загрузка работы:

```bash
curl -X POST "http://localhost:5000/api/works" \
  -F "file=@test_file.txt" \
  -F "studentName=Иванов Иван" \
  -F "assignmentId=Assignment-1"
```

### Получение отчетов:

```bash
# Замените {workId} на реальный ID работы
curl "http://localhost:5000/api/works/1/reports"
```

### Получение информации о работе:

```bash
curl "http://localhost:5000/api/works/1"
```

## Альтернативный способ: Запуск через скрипт

Создайте скрипт `run-local.sh`:

```bash
#!/bin/bash

# Запуск всех сервисов в фоне
cd FileStoringService && dotnet run --urls "http://localhost:8080" &
cd ../FileAnalysisService && dotnet run --urls "http://localhost:8081" &
cd ../ApiGateway && dotnet run --urls "http://localhost:5000" &

echo "Все сервисы запущены"
echo "FileStoringService: http://localhost:8080"
echo "FileAnalysisService: http://localhost:8081"
echo "ApiGateway: http://localhost:5000"
```

## Устранение проблем

### Ошибка подключения к БД:
- Убедитесь, что PostgreSQL запущен
- Проверьте строки подключения в appsettings.json
- Убедитесь, что базы данных созданы

### Порт уже занят:
- Измените порт в `--urls` параметре
- Обновите соответствующие URL в appsettings.json других сервисов

### Ошибки компиляции:
- Выполните `dotnet clean` и `dotnet restore`
- Убедитесь, что установлен .NET 9.0 SDK
- Проверьте версии пакетов в .csproj файлах

## Публикация для production

Для публикации каждого сервиса:

```bash
# FileStoringService
cd FileStoringService
dotnet publish -c Release -o ./publish

# FileAnalysisService
cd ../FileAnalysisService
dotnet publish -c Release -o ./publish

# ApiGateway
cd ../ApiGateway
dotnet publish -c Release -o ./publish
```

Запуск опубликованных версий:

```bash
cd FileStoringService/publish
./FileStoringService --urls "http://localhost:8080"
```

