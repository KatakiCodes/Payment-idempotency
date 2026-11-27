# Payment Idempotency - Simulador de Pagamentos com Idempotência

Projeto de estudo e implementação prática do conceito de **Idempotência** em pagamentos utilizando **ASP.NET Core WebAPI**, **Entity Framework Core**, banco de dados **SQLite** e frontend em **Angular** com tema em tom azul.

---

## 🛠️ Tecnologias Utilizadas

- **Backend**: ASP.NET Core WebAPI (.NET 11 / C#)
- **ORM**: Entity Framework Core com provider SQLite (`Microsoft.EntityFrameworkCore.Sqlite`)
- **Banco de Dados**: SQLite local (`payments.db` - ignorado no `.gitignore`)
- **Frontend**: Angular (Standalone Components, Zoneless Change Detection, HttpClient com Signals)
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

## 🚀 Como Executar o Projeto

### Pré-requisitos
- .NET SDK (8 ou superior)
- Node.js (v18+) e npm

### 1. Executando o Backend
Na raiz do projeto ou na pasta `Backend`:
```bash
cd Backend
dotnet run
```
O backend iniciará em `http://localhost:5182` (ou `https://localhost:7063`). O banco SQLite `payments.db` será criado automaticamente na primeira inicialização.

### 2. Executando o Frontend
Em outro terminal:
```bash
cd Frontend/Pi-frontend
npm start
```
O frontend Angular estará acessível em `http://localhost:4200`.

---

## 🧪 Testando os Cenários no Painel

O painel inclui botões dedicados para testar cada cenário:
1. **Enviar Pagamento**: Cria uma nova transação atômica.
2. **🔁 Retentar Mesma Chave (Replay / Cache)**: Demonstra a resposta retornada do banco sem reprocessar pagamento.
3. **⚠️ Alterar Valor com Mesma Chave (Conflito 409)**: Demonstra a rejeição por divergência de hash.
4. **💥 Simular Falha no Banco (Rollback 500)**: Simula uma exceção na transação para comprovar o rollback atômico.
5. **Inspeção ao Vivo do SQLite**: Permite visualizar em tempo real os registros nas tabelas `Payments` e `IdempotencyRecords`.
