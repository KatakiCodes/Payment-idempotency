import { Injectable, inject } from '@angular/core';
import { HttpClient, HttpHeaders, HttpResponse } from '@angular/common/http';
import { Observable } from 'rxjs';

export interface PaymentRequest {
  serviceName: string;
  amount: number;
  simulateDatabaseError?: boolean;
}

export interface Payment {
  id: string;
  serviceName: string;
  amount: number;
  status: string;
  createdAtUtc: string;
}

export interface IdempotencyRecord {
  idempotencyKey: string;
  requestPayloadHash: string;
  status: string;
  responseStatusCode: number;
  responseBody: string;
  createdAtUtc: string;
  paymentId?: string;
}

export interface PaymentResponse {
  id: string;
  serviceName: string;
  amount: number;
  status: string;
  createdAtUtc: string;
  idempotencyKey: string;
  isReplay: boolean;
}

@Injectable({
  providedIn: 'root'
})
export class PaymentService {
  private readonly http = inject(HttpClient);
  private readonly baseUrl = 'http://localhost:5182/api';

  processPayment(key: string, request: PaymentRequest): Observable<HttpResponse<any>> {
    const headers = new HttpHeaders({
      'Content-Type': 'application/json',
      'Idempotency-Key': key
    });

    return this.http.post<any>(`${this.baseUrl}/payments`, request, {
      headers,
      observe: 'response'
    });
  }

  getPayments(): Observable<Payment[]> {
    return this.http.get<Payment[]>(`${this.baseUrl}/payments`);
  }

  getIdempotencyRecords(): Observable<IdempotencyRecord[]> {
    return this.http.get<IdempotencyRecord[]>(`${this.baseUrl}/idempotency-records`);
  }

  resetDatabase(): Observable<{ message: string }> {
    return this.http.delete<{ message: string }>(`${this.baseUrl}/payments/reset`);
  }
}
