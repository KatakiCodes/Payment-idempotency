# Payment Idempotency - Simulador de Pagamentos com Idempotência

Projeto de estudo e implementação prática do conceito de **Idempotência** em pagamentos utilizando **ASP.NET Core WebAPI**, **Entity Framework Core**, banco de dados **SQLite** e frontend em **Angular** com tema em tom azul.

---

## 🛠️ Tecnologias Utilizadas

- **Backend**: ASP.NET Core WebAPI (.NET 11 / C#)
- **ORM**: Entity Framework Core com provider SQLite (`Microsoft.EntityFrameworkCore.Sqlite`)
- **Banco de Dados**: SQLite local (`payments.db` - ignorado no `.gitignore` e persistido via volume no Docker)
- **Frontend**: Angular (Standalone Components, Zoneless Change Detection, HttpClient com Signals)
- **Servidor Web Frontend**: Nginx Alpine (em contêiner com suporte a SPA routing e proxy reverso)
- **Contêinerização**: Docker (Multi-stage build) e Docker Compose
- **Segurança & Idempotência**: Validação de cabeçalho `Idempotency-Key` e hashing SHA-256 do payload

---

## 📐 Como a Idempotência foi Implementada

### 1. Envio da Requisição
O cliente (frontend) gera uma chave única (UUID/GUID) e a inclui no header HTTP `Idempotency-Key`, enviando o payload `{ serviceName: string, amount: decimal }`.

### 2. Validação e Hashing SHA-256 (Ajuste Fino 1)
O servidor calcula o hash SHA-256 do payload canônico (`{serviceName}:{amount}`). O hash ocupa espaço mínimo no banco, tem tamanho fixo (64 caracteres) e dispensa gerenciamento de chaves criptográficas.

### 3. Cenário 1: Nova Requisição em Transação Atômica
- O servidor inicia uma transação no banco de dados (`BeginTransactionAsync`).
- Grava tanto o `Payment` quanto o `IdempotencyRecord` (com status `COMPLETED`, `ResponseBody` e `ResponseStatusCode = 201`) na **mesma transação**.
- **Rollback em caso de erro**: Se ocorrer qualquer falha no banco de dados antes do commit, a transação inteira é revertida. Nem o pagamento nem a chave de idempotência são persistidos, e o servidor retorna `500 Internal Server Error`. Nesse cenário, o cliente pode retentar a operação reenviando a mesma chave inclusive com dados alterados.

### 4. Cenário 2: Retentativa (Retry)
Quando o cliente reenvia uma requisição com uma chave que já existe no banco:
- **Mesmo Body (Replay Idempotente - 200/201)**: Se o hash SHA-256 for idêntico, o servidor não executa uma nova cobrança. Ele consulta o banco e retorna diretamente a resposta original salva (`ResponseBody`), adicionando o header `X-Idempotency-Replayed: true`.
- **Body Diferente (Conflito - 409 Conflict)**: Se o cliente reenviar a mesma chave alterando o valor ou o nome do serviço, o servidor detecta a divergência entre o hash salvo e o novo hash, rejeitando a operação com status `409 Conflict`.

---

## 🚀 Como Executar o Projeto Localmente (Duas Vias)

Você pode executar o projeto de duas formas: **Via 1 (Docker / Docker Compose)** ou **Via 2 (Execução Local / CLI Nativo)**.

### 🐳 Via 1: Execução com Docker & Docker Compose (Recomendada)

Nesta modalidade, você não precisa instalar .NET SDK ou Node.js na sua máquina host — apenas o Docker. O Docker Compose sobe o Backend em ASP.NET Core e o Frontend com Nginx de forma integrada.

#### Pré-requisitos:
- Docker e Docker Compose instalados e em execução.

#### Passo a passo:

1. Na raiz do projeto, execute o comando de compilação e inicialização:
   ```bash
   docker compose up --build
   ```
   *(Ou em segundo plano adicionando a flag `-d`: `docker compose up -d --build`)*

2. Acesse no navegador:
   - **Frontend (Painel Angular)**: [http://localhost:4200](http://localhost:4200)
   - **Backend (WebAPI)**: [http://localhost:5182](http://localhost:5182)
   - **Especificação OpenAPI**: [http://localhost:5182/openapi/v1.json](http://localhost:5182/openapi/v1.json)

3. Para encerrar os contêineres:
   ```bash
   docker compose down
   ```
   *(Nota: O banco SQLite é mantido no volume nomeado `payment-sqlite-data`. Para apagar também os dados ao derrubar: `docker compose down -v`)*

---

### 💻 Via 2: Execução Nativa / Local CLI (Sem Docker)

Nesta modalidade, o Backend e o Frontend rodam diretamente no ambiente local da sua máquina.

#### Pré-requisitos:
- .NET SDK (versão 8 ou superior)
- Node.js (versão 18 ou superior) e npm

#### Passo a passo:

1. **Terminal 1 - Iniciar o Backend (.NET WebAPI)**:
   ```bash
   cd Backend
   dotnet run
   ```
   - O backend iniciará escutando em `http://localhost:5182`.
   - O banco SQLite local `payments.db` será criado automaticamente no primeiro acesso.

2. **Terminal 2 - Iniciar o Frontend (Angular Dev Server)**:
   ```bash
   cd Frontend/Pi-frontend
   npm install
   npm start
   ```
   - O servidor de desenvolvimento do Angular iniciará e abrirá em `http://localhost:4200`.

---

## 🧪 Testando os Cenários no Painel

O painel inclui botões dedicados para testar cada cenário de idempotência:
1. **Enviar Pagamento**: Cria uma nova transação atômica.
2. **🔁 1. Retentar Mesma Chave (Replay / Cache)**: Demonstra a resposta recuperada do SQLite com tag `REPLAY` (sem duplicar pagamento).
3. **⚠️ 2. Alterar Valor com Mesma Chave (Conflito 409)**: Demonstra a detecção de alteração do payload e retorno de `409 Conflict`.
4. **💥 3. Simular Falha no Banco (Rollback 500)**: Simula uma falha no banco para comprovar que nada é gravado e a chave fica liberada.
5. **Inspeção ao Vivo do SQLite**: Visualize diretamente na interface as tabelas `Payments` e `IdempotencyRecords`.
6. **Limpar Banco**: Botão para resetar o SQLite a qualquer momento para novos testes.
