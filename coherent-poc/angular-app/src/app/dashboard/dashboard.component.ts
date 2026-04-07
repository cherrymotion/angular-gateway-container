import { Component, OnInit } from '@angular/core';
import { LaserService } from './laser.service';
import { WritableSignal, signal } from '@angular/core';

@Component({
  selector: 'app-dashboard',
  templateUrl: './dashboard.component.html',
  styleUrls: ['./dashboard.component.scss'],
})
export class DashboardComponent implements OnInit {
  pulseEnergy: WritableSignal<number> = signal(0);
  voltage: WritableSignal<number> = signal(0);
  temperature: WritableSignal<number> = signal(0);
  errorSignal: WritableSignal<string | null> = signal(null);

  constructor(private laserService: LaserService) {}

  ngOnInit(): void {
    this.loadValues();
  }

  loadValues(): void {
    this.laserService.getValues().subscribe({
      next: (values) => {
        this.pulseEnergy.set(values.pulseEnergy);
        this.voltage.set(values.voltage);
        this.temperature.set(values.temperature);
        this.errorSignal.set(null);
      },
      error: (err) => {
        this.errorSignal.set('Failed to load values.');
      },
    });
  }

  setParam(param: 'pulse-energy' | 'voltage' | 'temperature', inputRef: HTMLInputElement): void {
    const value = parseFloat(inputRef.value);
    if (isNaN(value)) {
      this.errorSignal.set('Invalid input value.');
      return;
    }

    this.laserService.setValue(param, value).subscribe({
      next: () => {
        inputRef.value = '';
        this.loadValues();
      },
      error: (err) => {
        this.errorSignal.set('Failed to set value.');
      },
    });
  }
}
