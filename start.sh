#!/bin/bash

# 🚀 Notification Engine - Script de Inicialização
echo "🚀 Iniciando Notification Engine..."

# Verifica se Docker está rodando
if ! docker info > /dev/null 2>&1; then
    echo "❌ Docker não está rodando. Por favor, inicie o Docker primeiro."
    exit 1
fi

# Verifica se .env existe
if [ ! -f .env ]; then
    echo "⚠️  Arquivo .env não encontrado. Copiando .env.example..."
    cp .env.example .env
    echo "✅ Arquivo .env criado. Configure suas credenciais antes de continuar."
    echo "📝 Edite o arquivo .env com suas chaves de API:"
    echo "   - SENDGRID_API_KEY"
    echo "   - TWILIO_ACCOUNT_SID e TWILIO_AUTH_TOKEN"
    echo "   - FIREBASE_PROJECT_ID"
    echo ""
    read -p "Pressione Enter após configurar o .env para continuar..."
fi

# Para containers existentes
echo "🛑 Parando containers existentes..."
docker-compose down

# Sobe a infraestrutura primeiro
echo "🏗️  Subindo infraestrutura (MongoDB + RabbitMQ)..."
docker-compose up -d mongodb rabbitmq

# Aguarda serviços ficarem prontos
echo "⏳ Aguardando serviços ficarem prontos..."
sleep 10

# Verifica se MongoDB está pronto
echo "🔍 Verificando MongoDB..."
until docker exec notification-mongo mongosh --eval "print('MongoDB ready')" > /dev/null 2>&1; do
    echo "   Aguardando MongoDB..."
    sleep 2
done
echo "✅ MongoDB pronto!"

# Verifica se RabbitMQ está pronto
echo "🔍 Verificando RabbitMQ..."
until docker exec notification-rabbitmq rabbitmqctl status > /dev/null 2>&1; do
    echo "   Aguardando RabbitMQ..."
    sleep 2
done
echo "✅ RabbitMQ pronto!"

# Sobe a Dashboard API
echo "🖥️  Subindo Dashboard API..."
docker-compose up -d dashboard-api

# Sobe os Workers
echo "👷 Subindo Workers..."
docker-compose up -d email-worker sms-worker push-worker webhook-worker

# Aguarda tudo ficar pronto
echo "⏳ Aguardando todos os serviços ficarem prontos..."
sleep 15

# Mostra status
echo ""
echo "🎉 Notification Engine iniciado com sucesso!"
echo ""
echo "📊 Serviços disponíveis:"
echo "   • Dashboard API: http://localhost:5000"
echo "   • Swagger UI: http://localhost:5000/swagger"
echo "   • RabbitMQ Management: http://localhost:15672 (guest/guest)"
echo ""
echo "🧪 Teste rápido:"
echo 'curl -X POST http://localhost:5000/api/notifications \'
echo '  -H "Content-Type: application/json" \'
echo '  -d '"'"'{'
echo '    "templateId": "welcome-email",'
echo '    "recipient": "test@example.com",'
echo '    "channel": "Email",'
echo '    "variables": {"userName": "Teste"}'
echo '  }'"'"
echo ""
echo "📋 Para ver logs: docker-compose logs -f [service-name]"
echo "🛑 Para parar tudo: docker-compose down"