# Быстрый старт

## Вариант 1: Через Docker Compose (рекомендуется)

```bash
# Запуск всех сервисов
docker compose up --build

# В отдельном терминале - проверка
curl http://localhost:5000/swagger
```

## Вариант 2: Ручная сборка

### 1. Настройка PostgreSQL через Docker

**Способ 1: Через скрипт (рекомендуется):**
```bash
./setup-postgres.sh
```

**Способ 2: Через docker-compose:**
```bash
docker compose -f docker-compose.postgres.yml up -d
# Затем создайте базы данных:
docker exec -it postgres-antplag psql -U postgres -c "CREATE DATABASE filedb;"
docker exec -it postgres-antplag psql -U postgres -c "CREATE DATABASE analysisdb;"
```

**Способ 3: Вручную:**
```bash
# Запуск PostgreSQL контейнера
docker run --name postgres-antplag \
  -e POSTGRES_PASSWORD=mysecretpassword \
  -e POSTGRES_USER=postgres \
  -p 5432:5432 -d postgres:13

# Ожидание запуска (5 секунд)
sleep 5

# Создание баз данных
docker exec -it postgres-antplag psql -U postgres -c "CREATE DATABASE filedb;"
docker exec -it postgres-antplag psql -U postgres -c "CREATE DATABASE analysisdb;"
```

### 2. Восстановление зависимостей

```bash
dotnet restore PlagiarismSystem.sln
```

### 3. Сборка

```bash
dotnet build PlagiarismSystem.sln -c Release
```

### 4. Запуск (3 терминала)

**Терминал 1:**
```bash
cd FileStoringService
dotnet run --urls "http://localhost:8080"
```

**Терминал 2:**
```bash
cd FileAnalysisService
dotnet run --urls "http://localhost:8081"
```

**Терминал 3:**
```bash
cd ApiGateway
dotnet run --urls "http://localhost:5000"
```

### Или через скрипт:

```bash
./run-local.sh
```

## Проверка

Откройте в браузере:
- http://localhost:5000/swagger (ApiGateway)
- http://localhost:8080/swagger (FileStoringService)
- http://localhost:8081/swagger (FileAnalysisService)

## Тестирование

```bash
# Загрузка работы
curl -X POST "http://localhost:5000/api/works" \
  -F "file=@test.txt" \
  -F "studentName=Иванов" \
  -F "assignmentId=Assignment-1"

# Получение отчетов (замените 1 на реальный workId)
curl "http://localhost:5000/api/works/1/reports"

# Получение облака слов (PNG)
curl -o wordcloud.png "http://localhost:5000/api/works/1/wordcloud"
```

Подробная инструкция в файле `BUILD.md`

