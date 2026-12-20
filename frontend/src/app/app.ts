import { Component, OnInit, inject, signal } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';

interface Patient { id: string; patientNumber: number; firstName: string; lastName: string; dateOfBirth: string; email: string | null; phone: string | null }
interface PatientPage { total: number; items: Patient[] }
interface Doctor { id: string; fullName: string; department: string; specialty: string; appointmentMinutes: number; isActive: boolean; workingHours: { dayOfWeek: number; startsAt: string; endsAt: string }[] }
interface Appointment { id: string; patientId: string; patientName: string; doctorId: string; doctorName: string; startsAt: string; endsAt: string; status: number }
interface Examination { id: string; appointmentId: string; patientName: string; appointmentAt: string; chiefComplaint: string; observations: string | null; treatmentNotes: string | null; followUpRecommendation: string | null; diagnoses: string[]; completedAt: string | null }
interface CurrentUser { fullName: string; roles: string[] }

@Component({
  selector: 'app-root',
  imports: [ReactiveFormsModule],
  templateUrl: './app.html',
  styleUrl: './app.scss',
})
export class App implements OnInit {
  private http = inject(HttpClient);
  private fb = inject(FormBuilder);
  user = signal<CurrentUser | null>(null);
  view = signal<'patients' | 'doctors' | 'appointments' | 'examinations'>('patients');
  doctors = signal<Doctor[]>([]);
  appointments = signal<Appointment[]>([]);
  examinations = signal<Examination[]>([]);
  patientOptions = signal<Patient[]>([]);
  timeZone = signal('UTC');
  appointmentDate = signal('');
  appointmentAction = signal<'reschedule' | 'cancel' | null>(null);
  selectedAppointment = signal<Appointment | null>(null);
  actionBusy = signal(false);
  selectedDays = signal<number[]>([]);
  weekdays = [{ value: 1, label: 'Pazartesi' }, { value: 2, label: 'Salı' }, { value: 3, label: 'Çarşamba' }, { value: 4, label: 'Perşembe' }, { value: 5, label: 'Cuma' }, { value: 6, label: 'Cumartesi' }, { value: 0, label: 'Pazar' }];
  patients = signal<Patient[]>([]);
  total = signal(0);
  page = signal(1);
  search = signal('');
  loading = signal(true);
  error = signal('');
  notice = signal('');
  loginForm = this.fb.nonNullable.group({ email: ['', [Validators.required, Validators.email]], password: ['', Validators.required] });
  patientForm = this.fb.nonNullable.group({ firstName: ['', Validators.required], lastName: ['', Validators.required], dateOfBirth: ['', Validators.required], email: [''], phone: [''] });
  doctorForm = this.fb.nonNullable.group({ fullName: ['', Validators.required], email: ['', [Validators.required, Validators.email]], password: ['', [Validators.required, Validators.minLength(12)]], department: ['', Validators.required], specialty: ['', Validators.required], appointmentMinutes: [30, [Validators.required, Validators.min(5)]], startsAt: ['', Validators.required], endsAt: ['', Validators.required] });
  appointmentForm = this.fb.nonNullable.group({ patientId: ['', Validators.required], doctorId: ['', Validators.required], localStart: ['', Validators.required] });
  actionForm = this.fb.nonNullable.group({ localStart: [''], reason: [''] });
  examinationForm = this.fb.nonNullable.group({ appointmentId: ['', Validators.required], chiefComplaint: ['', Validators.required], observations: [''], diagnosis: [''], treatmentNotes: [''], followUpRecommendation: [''] });

  ngOnInit() {
    this.http.get('/api/auth/csrf').subscribe({
      next: () => this.http.get<CurrentUser>('/api/auth/me').subscribe({ next: user => { this.user.set(user); this.startSession(); }, error: () => this.loading.set(false) }),
      error: () => { this.error.set('API bağlantısı kurulamadı.'); this.loading.set(false); }
    });
  }

  login() {
    if (this.loginForm.invalid) return;
    this.error.set('');
    this.http.post<CurrentUser>('/api/auth/login', this.loginForm.getRawValue()).subscribe({
      next: user => { this.loginForm.reset(); this.http.get('/api/auth/csrf').subscribe({ next: () => { this.user.set(user); this.startSession(); }, error: () => this.error.set('Güvenli oturum başlatılamadı.') }); },
      error: () => this.error.set('Giriş başarısız. E-posta ve şifrenizi kontrol edin.')
    });
  }

  logout() {
    this.http.post('/api/auth/logout', {}).subscribe({
      next: () => this.http.get('/api/auth/csrf').subscribe({
        next: () => this.finishLogout(),
        error: () => { this.finishLogout(); this.error.set('Güvenli oturum yenilenemedi.'); }
      }),
      error: () => this.error.set('Çıkış yapılamadı.')
    });
  }

  finishLogout() {
    this.user.set(null);
    this.patients.set([]);
    this.doctors.set([]);
    this.appointments.set([]);
    this.examinations.set([]);
    this.closeAppointmentAction();
  }

  startSession() {
    const roles = this.user()?.roles ?? [];
    this.http.get<{ timeZoneId: string }>('/api/appointments/settings').subscribe({ next: data => {
      this.timeZone.set(data.timeZoneId);
      this.appointmentDate.set(new Intl.DateTimeFormat('en-CA', { timeZone: data.timeZoneId, year: 'numeric', month: '2-digit', day: '2-digit' }).format(new Date()));
      this.loadAppointments();
    }});
    this.loadDoctors();
    if (roles.includes('Doctor')) { this.view.set('appointments'); this.loadExaminations(); this.loading.set(false); }
    else this.loadPatients();
  }

  openView(view: 'patients' | 'doctors' | 'appointments' | 'examinations') {
    this.error.set(''); this.notice.set(''); this.closeAppointmentAction(); this.view.set(view);
    if (view === 'patients') this.loadPatients();
    if (view === 'doctors') this.loadDoctors();
    if (view === 'appointments') { this.loadAppointments(); if (!this.user()?.roles.includes('Doctor')) this.loadPatientOptions(''); }
    if (view === 'examinations') { this.loadAppointments(); this.loadExaminations(); }
  }

  loadDoctors() {
    this.http.get<Doctor[]>('/api/doctors').subscribe({ next: doctors => this.doctors.set(doctors), error: () => this.error.set('Doktorlar yüklenemedi.') });
  }

  toggleDay(day: number) { this.selectedDays.update(days => days.includes(day) ? days.filter(value => value !== day) : [...days, day]); }

  createDoctor() {
    if (this.doctorForm.invalid || !this.selectedDays().length) return;
    const { startsAt, endsAt, ...details } = this.doctorForm.getRawValue();
    this.http.post('/api/doctors', { ...details, workingHours: this.selectedDays().map(dayOfWeek => ({ dayOfWeek, startsAt: `${startsAt}:00`, endsAt: `${endsAt}:00` })) }).subscribe({
      next: () => { this.doctorForm.reset({ appointmentMinutes: 30 }); this.selectedDays.set([]); this.notice.set('Doktor kaydedildi.'); this.loadDoctors(); },
      error: () => this.error.set('Doktor kaydedilemedi. Bilgileri kontrol edin.')
    });
  }

  loadPatientOptions(search: string) {
    this.http.get<PatientPage>('/api/patients', { params: { search, page: 1, pageSize: 100 } }).subscribe({ next: result => this.patientOptions.set(result.items), error: () => this.error.set('Hasta seçenekleri yüklenemedi.') });
  }

  loadAppointments() {
    if (!this.appointmentDate()) return;
    this.http.get<Appointment[]>('/api/appointments', { params: { date: this.appointmentDate() } }).subscribe({ next: items => this.appointments.set(items), error: () => this.error.set('Randevular yüklenemedi.') });
  }

  createAppointment() {
    if (this.appointmentForm.invalid) return;
    this.http.post('/api/appointments', this.appointmentForm.getRawValue()).subscribe({
      next: () => { this.notice.set('Randevu oluşturuldu.'); this.appointmentForm.reset(); this.loadAppointments(); },
      error: response => this.error.set(response.status === 409 ? 'Bu saatte doktorun başka randevusu var.' : 'Randevu oluşturulamadı. Çalışma saatini ve bilgileri kontrol edin.')
    });
  }

  changeStatus(appointment: Appointment, status: number) {
    this.http.patch(`/api/appointments/${appointment.id}/status`, { status }).subscribe({ next: () => { this.notice.set('Randevu güncellendi.'); this.loadAppointments(); }, error: () => this.error.set('Randevu durumu güncellenemedi.') });
  }

  beginAppointmentAction(appointment: Appointment, action: 'reschedule' | 'cancel') {
    this.error.set(''); this.notice.set('');
    this.selectedAppointment.set(appointment);
    this.appointmentAction.set(action);
    this.actionForm.reset();
  }

  closeAppointmentAction() {
    this.appointmentAction.set(null);
    this.selectedAppointment.set(null);
    this.actionForm.reset();
  }

  saveAppointmentAction() {
    const appointment = this.selectedAppointment();
    const action = this.appointmentAction();
    if (!appointment || !action) return;
    const { localStart, reason } = this.actionForm.getRawValue();
    if (action === 'reschedule' && !localStart) return;
    if (action === 'cancel' && !reason.trim()) return;
    this.actionBusy.set(true);
    const request = action === 'reschedule'
      ? this.http.put(`/api/appointments/${appointment.id}`, { patientId: appointment.patientId, doctorId: appointment.doctorId, localStart })
      : this.http.patch(`/api/appointments/${appointment.id}/status`, { status: 4, reason: reason.trim() });
    request.subscribe({
      next: () => { this.actionBusy.set(false); this.closeAppointmentAction(); this.notice.set(action === 'cancel' ? 'Randevu iptal edildi.' : 'Randevu taşındı.'); this.loadAppointments(); },
      error: () => { this.actionBusy.set(false); this.error.set(action === 'cancel' ? 'Randevu iptal edilemedi.' : 'Randevu taşınamadı. Saati kontrol edin.'); }
    });
  }

  loadExaminations() {
    this.http.get<Examination[]>('/api/examinations').subscribe({ next: items => this.examinations.set(items), error: () => this.error.set('Muayene geçmişi yüklenemedi.') });
  }

  completeExamination() {
    if (this.examinationForm.invalid) return;
    const { diagnosis, ...details } = this.examinationForm.getRawValue();
    this.http.post('/api/examinations', { ...details, diagnoses: diagnosis.trim() ? [diagnosis.trim()] : [] }).subscribe({
      next: () => { this.notice.set('Muayene tamamlandı.'); this.examinationForm.reset(); this.loadAppointments(); this.loadExaminations(); },
      error: () => this.error.set('Muayene kaydedilemedi. Randevu durumunu ve bilgileri kontrol edin.')
    });
  }

  formatTime(value: string) { return new Intl.DateTimeFormat('tr-TR', { timeZone: this.timeZone(), day: '2-digit', month: '2-digit', year: 'numeric', hour: '2-digit', minute: '2-digit' }).format(new Date(value)); }
  statusLabel(status: number) { return ['Planlandı', 'Giriş yapıldı', 'Muayenede', 'Tamamlandı', 'İptal', 'Gelmedi'][status] ?? 'Bilinmiyor'; }

  loadPatients() {
    this.loading.set(true);
    this.http.get<PatientPage>('/api/patients', { params: { search: this.search(), page: this.page(), pageSize: 20 } }).subscribe({
      next: result => { this.patients.set(result.items); this.total.set(result.total); this.loading.set(false); },
      error: () => { this.error.set('Hastalar yüklenemedi.'); this.loading.set(false); }
    });
  }

  formatDate(value: string) { const [year, month, day] = value.split('-'); return `${day}.${month}.${year}`; }

  find(value: string) { this.search.set(value); this.page.set(1); this.loadPatients(); }
  changePage(value: number) { this.page.set(value); this.loadPatients(); }

  createPatient() {
    if (this.patientForm.invalid) return;
    this.error.set(''); this.notice.set('');
    this.http.post('/api/patients', { ...this.patientForm.getRawValue(), emergencyContact: null }).subscribe({
      next: () => { this.patientForm.reset(); this.notice.set('Hasta kaydedildi.'); this.loadPatients(); },
      error: () => this.error.set('Hasta kaydedilemedi. Formu kontrol edip tekrar deneyin.')
    });
  }
}
