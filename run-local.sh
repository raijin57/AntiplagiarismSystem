#!/bin/bash

# Скрипт для запуска всех сервисов локально

echo "=== Запуск сервисов AntiPlag ==="
echo ""

# Останавливаем docker-compose стек, если он запущен, чтобы не было конфликтов портов
echo "Остановка docker-compose (если запущен)..."
docker compose down >/dev/null 2>&1 || true
docker stop antiplag-postgres-1 antiplag-filestoringservice-1 antiplag-fileanalysisservice-1 antiplag-apigateway-1 >/dev/null 2>&1 || true
echo "  ✓ docker-compose стэк остановлен (или не был запущен)"

# Проверка наличия .NET SDK
if ! command -v dotnet &> /dev/null; then
    echo "Ошибка: .NET SDK не установлен"
    exit 1
fi

# Проверка и запуск PostgreSQL через Docker
echo "Проверка PostgreSQL..."
if docker ps | grep -q "postgres-antplag"; then
    echo "  ✓ PostgreSQL контейнер уже запущен"
elif docker ps -a | grep -q "postgres-antplag"; then
    echo "  Запуск существующего PostgreSQL контейнера..."
    docker start postgres-antplag
    sleep 2
    echo "  ✓ PostgreSQL контейнер запущен"
else
    echo "  PostgreSQL контейнер не найден. Запуск скрипта настройки..."
    if [ -f "./setup-postgres.sh" ]; then
        ./setup-postgres.sh
    else
        echo "  Ошибка: скрипт setup-postgres.sh не найден"
        echo "  Запустите: ./setup-postgres.sh"
        exit 1
    fi
fi

# Проверка доступности PostgreSQL
echo "  Проверка подключения к PostgreSQL..."
sleep 2
if docker exec postgres-antplag pg_isready -U postgres > /dev/null 2>&1; then
    echo "  ✓ PostgreSQL готов к работе"
else
    echo "  ⚠ Предупреждение: PostgreSQL может быть еще не готов, продолжаем..."
fi

echo ""

# Функция для запуска сервиса
run_service() {
    local service_name=$1
    local port=$2
    local dir=$3
    
    echo "Запуск $service_name на порту $port..."
    cd "$dir" || exit 1
    ASPNETCORE_ENVIRONMENT=Development dotnet run --urls "http://localhost:$port" &
    echo "  ✓ $service_name запущен (PID: $!)"
    cd ..
    sleep 2
}

# Остановка предыдущих процессов (если есть)
echo "Остановка предыдущих процессов..."
pkill -f "dotnet.*FileStoringService" 2>/dev/null
pkill -f "dotnet.*FileAnalysisService" 2>/dev/null
pkill -f "dotnet.*ApiGateway" 2>/dev/null
# Также убиваем процессы на портах
lsof -ti:8080 | xargs kill -9 2>/dev/null
lsof -ti:8081 | xargs kill -9 2>/dev/null
lsof -ti:5000 | xargs kill -9 2>/dev/null
sleep 2

# Запуск сервисов
run_service "FileStoringService" "8080" "FileStoringService"
run_service "FileAnalysisService" "8081" "FileAnalysisService"
# ApiGateway запускаем с явным указанием порта и без launchSettings.json
echo "Запуск ApiGateway на порту 5000..."
cd ApiGateway || exit 1
ASPNETCORE_ENVIRONMENT=Development DOTNET_LAUNCH_PROFILE="" dotnet run --urls "http://localhost:5000" &
echo "  ✓ ApiGateway запущен (PID: $!)"
cd ..
sleep 2

echo ""
echo "=== Все сервисы запущены ==="
echo ""
echo "FileStoringService:  http://localhost:8080/swagger"
echo "FileAnalysisService: http://localhost:8081/swagger"
echo "ApiGateway:          http://localhost:5000/swagger"
echo ""
echo "Для остановки всех сервисов выполните: pkill -f dotnet"

