# 🚀 Notification Engine - Sistema Distribuído de Notificações Multi-Canal

Sistema empresarial completo de notificações construído com **C# .NET 8**, **MongoDB**, **RabbitMQ** e **Docker**. Arquitetura baseada em microserviços com workers especializados, processamento assíncrono e alta disponibilidade.

## 🎯 Características Principais

### 📡 **Multi-Canal Integrado**
- **📧 Email** - Integração com SendGrid (HTML + texto)
- **📱 SMS** - Integração com Twilio (suporte internacional)
- **🔔 Push** - Integração com Firebase Cloud Messaging
- **🔗 Webhook** - Callbacks HTTP customizáveis

### ⚡ **Processamento Assíncrono Avançado**
- **Filas RabbitMQ** com MassTransit para alta performance
- **Workers especializados** por canal (escalabilidade independente)
- **Retry automático** com backoff exponencial
- **Dead Letter Queue** para tratamento de falhas
- **Priorização** de mensagens (High, Medium, Low)

### 🎨 **Sistema de Templates Dinâmicos**
- **Liquid.NET** para templates flexíveis
- **Suporte HTML/Texto** para emails
- **Validação automática** de variáveis obrigatórias
- **CRUD completo** via API REST

### ⏰ **Agendamento Inteligente**
- **Quartz.NET** para jobs distribuídos
- **Notificações agendadas** com precisão de minuto
- **Reprocessamento automático** de falhas
- **Monitoramento** de jobs em tempo real

### 📊 **Observabilidade Completa**
- **Logs estruturados** com Serilog
- **Métricas detalhadas** por canal e status
- **Health checks** para todos os serviços
- **Dashboard API** com estatísticas em tempo real

## 🏗️ Arquitetura do Sistema

```mermaid
graph TB
    subgraph "API Layer"
        API[Dashboard API<br/>:5000]
    end
    
    subgraph "Message Broker"
        RMQ[RabbitMQ<br/>:5672]
        RMQUI[Management UI<br/>:15672]
    end
    
    subgraph "Workers Layer"
        EW[Email Worker<br/>SendGrid]
        SW[SMS Worker<br/>Twilio]
        PW[Push Worker<br/>Firebase]
        WW[Webhook Worker<br/>HTTP]
    end
    
    subgraph "Storage Layer"
        MONGO[(MongoDB<br/>:27017)]
    end
    
    subgraph "Scheduler"
        QUARTZ[Quartz.NET<br/>Jobs]
    end
    
    subgraph "External Services"
        SG[SendGrid API]
        TW[Twilio API]
        FB[Firebase FCM]
        EXT[External APIs]
    end
    
    API --> RMQ
    API --> MONGO
    
    RMQ --> EW
    RMQ --> SW
    RMQ --> PW
    RMQ --> WW
    
    EW --> MONGO
    SW --> MONGO
    PW --> MONGO
    WW --> MONGO
    
    EW --> SG
    SW --> TW
    PW --> FB
    WW --> EXT
    
    QUARTZ --> RMQ
    QUARTZ --> MONGO
    
    style API fill:#e1f5fe
    style RMQ fill:#f3e5f5
    style MONGO fill:#e8f5e8
    style QUARTZ fill:#fff3e0
```

## 🚀 Início Rápido

### 1. **Configuração Inicial**
```bash
# Clone o repositório
git clone https://github.com/ArthurDS-tech/Notification-Engine.git
cd Notification-Engine

# Configure as variáveis de ambiente
cp .env.example .env
# Edite .env com suas credenciais de API
```

### 2. **Inicialização com Docker**
```bash
# Windows
start.bat

# Linux/Mac
chmod +x start.sh && ./start.sh

# Ou manualmente
docker-compose up -d
```

### 3. **Teste da API**
```bash
# Enviar notificação de boas-vindas
curl -X POST http://localhost:5000/api/notifications \
  -H "Content-Type: application/json" \
  -d '{
    "templateId": "welcome-email",
    "recipient": "usuario@exemplo.com",
    "channel": "Email",
    "priority": "High",
    "variables": {
      "userName": "João Silva",
      "companyName": "Minha Empresa"
    }
  }'

# Verificar estatísticas
curl http://localhost:5000/api/notifications/stats
```

## 📁 Estrutura do Projeto

```
📦 Notification-Engine/
├── 🏗️ src/
│   ├── 📋 NotificationEngine.Domain/           # Entidades, Enums, Interfaces
│   │   ├── Entities/                           # NotificationMessage, Template
│   │   ├── Enums/                             # Channel, Status, Priority
│   │   └── Interfaces/                        # Contratos de repositórios
│   │
│   ├── 🎯 NotificationEngine.Application/      # Casos de Uso (CQRS)
│   │   ├── Commands/                          # SendNotificationCommand
│   │   ├── Handlers/                          # MediatR Handlers
│   │   ├── Services/                          # NotificationService
│   │   └── Validators/                        # FluentValidation
│   │
│   ├── 🔧 NotificationEngine.Infrastructure/   # Implementações Concretas
│   │   ├── Providers/                         # Email, SMS, Push, Webhook
│   │   ├── Repositories/                      # MongoDB Repositories
│   │   └── Services/                          # LiquidTemplateEngine
│   │
│   ├── 👷 NotificationEngine.Workers/          # Background Services
│   │   ├── Consumers/                         # MassTransit Consumers
│   │   ├── Jobs/                              # Quartz.NET Jobs
│   │   ├── Messages/                          # Message Contracts
│   │   └── Services/                          # Worker Services
│   │
│   └── 🖥️ NotificationEngine.DashboardApi/     # REST API
│       ├── Controllers/                       # API Controllers
│       └── Program.cs                         # Startup Configuration
│
├── 🐳 Docker/
│   ├── docker-compose.yml                    # Orquestração completa
│   ├── Dockerfile (Workers)                  # Container dos Workers
│   └── Dockerfile (API)                      # Container da API
│
├── 📜 Scripts/
│   ├── start.sh                              # Inicialização Linux/Mac
│   └── start.bat                             # Inicialização Windows
│
└── 📚 Docs/
    ├── README.md                             # Este arquivo
    ├── .env.example                          # Configuração de exemplo
    └── IMPLEMENTATION_SUMMARY.md             # Resumo técnico
```

## ⚙️ Configuração Detalhada

### 🔐 **Variáveis de Ambiente (.env)**
```bash
# Banco de Dados
MONGODB_CONNECTION_STRING=mongodb://admin:password123@mongodb:27017/notifications?authSource=admin

# Message Broker
RABBITMQ_CONNECTION_STRING=amqp://guest:guest@rabbitmq:5672/

# Provedores de Notificação
SENDGRID_API_KEY=SG.sua-chave-sendgrid-aqui
TWILIO_ACCOUNT_SID=ACxxxxxxxxxxxxxxxxxxxxx
TWILIO_AUTH_TOKEN=sua-auth-token-twilio
FIREBASE_PROJECT_ID=seu-projeto-firebase

# Configuração de Workers
WORKER_TYPE=All  # All, Email, SMS, Push, Webhook ou "Email,SMS"
```

### 🎨 **Templates de Exemplo**
```json
{
  "id": "welcome-email",
  "name": "Email de Boas-vindas",
  "channel": "Email",
  "subject": "Bem-vindo à {{ companyName }}, {{ userName }}! 🎉",
  "body": "Olá {{ userName }},\n\nSeja muito bem-vindo à {{ companyName }}!",
  "htmlBody": "<h1>Bem-vindo, {{ userName }}! 🎉</h1><p>Seja muito bem-vindo à <strong>{{ companyName }}</strong>!</p>",
  "requiredVariables": ["userName", "companyName"]
}
```

## 📊 Monitoramento e Observabilidade

### 🎛️ **Dashboards Disponíveis**
- **📈 API Dashboard**: http://localhost:5000/swagger
- **📊 Estatísticas**: http://localhost:5000/api/notifications/stats
- **🐰 RabbitMQ Management**: http://localhost:15672 (guest/guest)
- **🔍 Health Checks**: http://localhost:5000/health

### 📈 **Métricas Coletadas**
- **Throughput** por canal (msgs/min)
- **Taxa de sucesso/falha** por provider
- **Latência média** de processamento
- **Filas** e backlog em tempo real
- **Status dos workers** e jobs

### � *R*Logs Estruturados**
```json
{
  "timestamp": "2024-01-15T10:30:00.000Z",
  "level": "Information",
  "message": "Notificação {NotificationId} enviada com sucesso via {Channel}",
  "properties": {
    "NotificationId": "123e4567-e89b-12d3-a456-426614174000",
    "Channel": "Email",
    "Recipient": "user@example.com",
    "ProcessingTime": "00:00:01.234"
  }
}
```

## 🔄 Fluxo de Processamento

### 1. **Recepção da Notificação**
```mermaid
sequenceDiagram
    participant Client
    participant API
    participant RabbitMQ
    participant MongoDB
    
    Client->>API: POST /api/notifications
    API->>MongoDB: Salva notificação (Pending)
    API->>RabbitMQ: Publica na fila do canal
    API->>Client: 202 Accepted
```

### 2. **Processamento pelo Worker**
```mermaid
sequenceDiagram
    participant RabbitMQ
    participant Worker
    participant MongoDB
    participant Provider
    
    RabbitMQ->>Worker: Consome mensagem
    Worker->>MongoDB: Busca notificação + template
    Worker->>Worker: Renderiza template
    Worker->>Provider: Envia notificação
    Provider->>Worker: Confirma envio
    Worker->>MongoDB: Atualiza status (Delivered)
```

## 🧪 Testes e Desenvolvimento

### **Executar Localmente**
```bash
# Infraestrutura
docker-compose up -d mongodb rabbitmq

# Workers (desenvolvimento)
cd src/NotificationEngine.Workers
dotnet run

# API (desenvolvimento)
cd src/NotificationEngine.DashboardApi
dotnet run --urls="http://localhost:5000"
```

### **Testes Automatizados**
```bash
# Testes unitários
dotnet test

# Testes com cobertura
dotnet test --collect:"XPlat Code Coverage"

# Testes de integração
dotnet test --filter Category=Integration
```

## 🚀 Escalabilidade e Performance

### **Workers Especializados**
```yaml
# Escalar workers independentemente
services:
  email-worker:
    deploy:
      replicas: 3  # 3 instâncias para alto volume de emails
  
  sms-worker:
    deploy:
      replicas: 1  # 1 instância (rate limits do Twilio)
```

### **Configuração de Filas**
| Canal | Retry Policy | Timeout | DLQ |
|-------|-------------|---------|-----|
| Email | 3x exponencial | 30s | ✅ |
| SMS | 2x exponencial | 60s | ✅ |
| Push | 3x exponencial | 30s | ✅ |
| Webhook | 5x exponencial | 120s | ✅ |

## 🛠️ Troubleshooting

### **Problemas Comuns**

**❌ Worker não processa mensagens**
```bash
# Verificar logs do worker
docker-compose logs -f email-worker

# Verificar filas no RabbitMQ
curl -u guest:guest http://localhost:15672/api/queues
```

**❌ Conexão com MongoDB**
```bash
# Testar conexão
docker exec -it notification-mongo mongosh -u admin -p password123
```

**❌ Templates não renderizam**
```bash
# Verificar templates no banco
docker exec -it notification-mongo mongosh -u admin -p password123
use notifications
db.templates.find().pretty()
```

## 📚 API Reference

### **Notificações**
| Método | Endpoint | Descrição |
|--------|----------|-----------|
| `POST` | `/api/notifications` | Enviar nova notificação |
| `GET` | `/api/notifications/{id}` | Buscar notificação por ID |
| `GET` | `/api/notifications/pending` | Listar notificações pendentes |
| `GET` | `/api/notifications/stats` | Estatísticas detalhadas |

### **Templates**
| Método | Endpoint | Descrição |
|--------|----------|-----------|
| `GET` | `/api/templates` | Listar todos os templates |
| `GET` | `/api/templates/{id}` | Buscar template específico |
| `POST` | `/api/templates` | Criar novo template |
| `PUT` | `/api/templates/{id}` | Atualizar template |
| `DELETE` | `/api/templates/{id}` | Remover template |

## 🤝 Contribuindo

1. **Fork** o projeto
2. **Crie** uma branch para sua feature (`git checkout -b feature/nova-funcionalidade`)
3. **Commit** suas mudanças (`git commit -am 'Adiciona nova funcionalidade'`)
4. **Push** para a branch (`git push origin feature/nova-funcionalidade`)
5. **Abra** um Pull Request

## 📄 Licença

Este projeto está licenciado sob a **MIT License** - veja o arquivo [LICENSE](LICENSE) para detalhes.

---

<div align="center">

**🚀 Desenvolvido por [Arthur DS](https://github.com/ArthurDS-tech)**

*Sistema de notificações empresarial que realmente funciona em produção*

[![GitHub](https://img.shields.io/badge/GitHub-ArthurDS--tech-blue?style=flat-square&logo=github)](https://github.com/ArthurDS-tech)
[![LinkedIn](https://img.shields.io/badge/LinkedIn-Arthur%20DS-blue?style=flat-square&logo=linkedin)](https://linkedin.com/in/arthur-ds)

</div>