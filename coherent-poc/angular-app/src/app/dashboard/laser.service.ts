import { Injectable } from "@angular/core";
import { HttpClient } from "@angular/common/http";
import { Observable } from "rxjs";

@Injectable({
  providedIn: "root",
})
export class LaserService {
  private readonly API_BASE = "/api/laser";

  constructor(private http: HttpClient) {}

  getValues(): Observable<{
    pulseEnergy: number;
    voltage: number;
    temperature: number;
  }> {
    return this.http.get<{
      pulseEnergy: number;
      voltage: number;
      temperature: number;
    }>(`${this.API_BASE}/values`);
  }

  setValue(
    param: "pulse-energy" | "voltage" | "temperature",
    value: number,
  ): Observable<void> {
    return this.http.post<void>(`${this.API_BASE}/${param}`, { value });
  }

  getStatus(): string {
    return "Laser is operational";
  }
}
