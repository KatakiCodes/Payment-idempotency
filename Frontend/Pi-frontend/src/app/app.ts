import { Component, OnInit, inject, signal } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { HttpResponse, HttpErrorResponse } from '@angular/common/http';
import { PaymentService, Payment, IdempotencyRecord } from './services/payment.service';

interface RequestLog {
  timestamp: string;
  idempotencyKey: string;
  serviceName: string;
  amount: number;
  statusCode: number;
  isReplay: boolean;
  type: 'success' | 'replay' | 'conflict' | 'error';
  message: string;
}

@Component({
  selector: 'app-root',
  standalone: true,
  imports: [CommonModule, FormsModule],
  templateUrl: './app.html',
  styleUrl: './app.scss'
})
export class App implements OnInit {
  private readonly paymentService = inject(PaymentService);

  // Formulário
  serviceName = signal<string>('Assinatura Cloud Pro');
  amount = signal<number>(149.90);
  idempotencyKey = signal<string>('');
  simulateDbError = signal<boolean>(false);

  // Estados de execução
  loading = signal<boolean>(false);
  lastResponseData = signal<any | null>(null);
  lastStatusCode = signal<number | null>(null);
  lastResultType = signal<'success' | 'replay' | 'conflict' | 'error' | null>(null);
  lastResultTitle = signal<string>('');
  lastResultExplanation = signal<string>('');

  // Dados do banco
  payments = signal<Payment[]>([]);
  idempotencyRecords = signal<IdempotencyRecord[]>([]);
  loadingDb = signal<boolean>(false);

  // Histórico da sessão
  logs = signal<RequestLog[]>([]);

  ngOnInit(): void {
    this.generateNewKey();
    this.refreshDatabaseState();
  }

  generateNewKey(): void {
    this.idempotencyKey.set(crypto.randomUUID());
  }

  sendPayment(): void {
    const key = this.idempotencyKey().trim();
    const service = this.serviceName().trim();
    const val = Number(this.amount());

    if (!key) {
      alert('Por favor, informe uma chave de idempotência.');
      return;
    }
    if (!service) {
      alert('Por favor, informe o nome do serviço.');
      return;
    }
    if (isNaN(val) || val <= 0) {
      alert('O valor deve ser um número maior que zero.');
      return;
    }

    this.loading.set(true);
    this.lastResponseData.set(null);
    this.lastStatusCode.set(null);
    this.lastResultType.set(null);

    this.paymentService.processPayment(key, {
      serviceName: service,
      amount: val,
      simulateDatabaseError: this.simulateDbError()
    }).subscribe({
      next: (res: HttpResponse<any>) => {
        this.loading.set(false);
        const status = res.status;
        const body = res.body;
        const isReplay = res.headers.get('X-Idempotency-Replayed') === 'true' || body?.isReplay === true;

        this.lastStatusCode.set(status);
        this.lastResponseData.set(body);

        if (isReplay) {
          this.lastResultType.set('replay');
          this.lastResultTitle.set('Cenário 2: Resposta Idempotente (Replay)');
          this.lastResultExplanation.set(
            'A chave já existia no banco com o mesmo payload. Nenhuma nova cobrança foi gerada. O servidor consultou o banco e retornou a resposta original salva.'
          );
          this.addLog(key, service, val, status, true, 'replay', 'Resposta idempotente retornada do banco (Replay)');
        } else {
          this.lastResultType.set('success');
          this.lastResultTitle.set('Cenário 1/2: Pagamento Criado com Sucesso');
          this.lastResultExplanation.set(
            'Transação atômica concluída: o pagamento e a chave de idempotência (com status COMPLETED, hash e resposta) foram gravados no SQLite juntos.'
          );
          this.addLog(key, service, val, status, false, 'success', 'Novo pagamento e chave gravados atomicamente');
        }

        this.refreshDatabaseState();
      },
      error: (err: HttpErrorResponse) => {
        this.loading.set(false);
        const status = err.status || 500;
        const errorBody = err.error || { message: err.message };

        this.lastStatusCode.set(status);
        this.lastResponseData.set(errorBody);

        if (status === 409) {
          this.lastResultType.set('conflict');
          this.lastResultTitle.set('Cenário 2: Conflito de Idempotência (409 Conflict)');
          this.lastResultExplanation.set(
            'A chave de idempotência já foi utilizada anteriormente, mas os dados da requisição (valor ou serviço) foram alterados. O servidor detectou divergência no hash SHA-256 e rejeitou a operação.'
          );
          this.addLog(key, service, val, status, false, 'conflict', 'Conflito de hash detectado (mesma chave, dados alterados)');
        } else if (status === 500) {
          this.lastResultType.set('error');
          this.lastResultTitle.set('Cenário 1: Erro no Banco com Rollback (500 Error)');
          this.lastResultExplanation.set(
            'Ocorreu uma falha na transação do banco. Graças à atomicidade, NENHUM dado foi persistido (nem pagamento, nem chave). É seguro retentar com a mesma chave ou com dados diferentes.'
          );
          this.addLog(key, service, val, status, false, 'error', 'Transação revertida (Rollback). Nada gravado no banco');
        } else {
          this.lastResultType.set('error');
          this.lastResultTitle.set(`Erro ${status}`);
          this.lastResultExplanation.set(errorBody?.message || 'Erro inesperado.');
          this.addLog(key, service, val, status, false, 'error', errorBody?.message || 'Erro na requisição');
        }

        this.refreshDatabaseState();
      }
    });
  }

  // Ações rápidas para demonstração dos cenários
  testRetrySame(): void {
    this.simulateDbError.set(false);
    this.sendPayment();
  }

  testRetryConflict(): void {
    this.simulateDbError.set(false);
    // Altera o valor ligeiramente para demonstrar o conflito de hash
    const current = Number(this.amount()) || 100;
    this.amount.set(parseFloat((current + 25.50).toFixed(2)));
    this.sendPayment();
  }

  testSimulateFailure(): void {
    this.simulateDbError.set(true);
    this.sendPayment();
  }

  refreshDatabaseState(): void {
    this.loadingDb.set(true);
    this.paymentService.getPayments().subscribe({
      next: (data) => {
        this.payments.set(data || []);
        this.loadingDb.set(false);
      },
      error: () => this.loadingDb.set(false)
    });

    this.paymentService.getIdempotencyRecords().subscribe({
      next: (data) => {
        this.idempotencyRecords.set(data || []);
      },
      error: () => {}
    });
  }

  resetDatabase(): void {
    if (confirm('Deseja realmente limpar todos os registros do banco de dados SQLite?')) {
      this.paymentService.resetDatabase().subscribe({
        next: () => {
          this.refreshDatabaseState();
          this.lastResponseData.set(null);
          this.lastStatusCode.set(null);
          this.lastResultType.set(null);
          this.generateNewKey();
        }
      });
    }
  }

  private addLog(key: string, service: string, amount: number, status: number, isReplay: boolean, type: RequestLog['type'], message: string): void {
    const log: RequestLog = {
      timestamp: new Date().toLocaleTimeString('pt-BR'),
      idempotencyKey: key,
      serviceName: service,
      amount,
      statusCode: status,
      isReplay,
      type,
      message
    };
    this.logs.update(list => [log, ...list.slice(0, 9)]);
  }
}
