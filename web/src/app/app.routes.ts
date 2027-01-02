import { Routes } from '@angular/router';

import { has, refused, signedIn, signedOut, start } from './auth/guards';
import { Home } from './home/home';
import { MotorcycleForm } from './motorcycles/motorcycle-form';
import { MotorcycleList } from './motorcycles/motorcycle-list';
import { NotificationList } from './notifications/notification-list';
import { NotFound } from './not-found/not-found';
import { LicencePhoto } from './registration/licence-photo';
import { Available } from './rental/available';
import { Confirm, somethingChosen } from './rental/confirm';
import { Payment } from './rental/payment';
import { RentalView } from './rental/rental';
import { Rentals } from './rental/rentals';
import { ReturnRental } from './rental/return';
import { Registration } from './registration/registration';
import { SignUpForm } from './registration/sign-up-form';
import { Shell } from './shell/shell';
import { Callback } from './signin/callback';
import { SignIn } from './signin/sign-in';

export const routes: Routes = [
  { path: '', pathMatch: 'full', component: SignIn, canActivate: [start], data: { state: 'start' } },
  { path: 'signin/callback', component: Callback },
  { path: 'signin/unavailable', component: SignIn, data: { state: 'unavailable' } },
  { path: 'signin/ended', component: SignIn, canActivate: [signedOut], data: { state: 'ended' } },
  { path: 'signin/forbidden', component: SignIn, canActivate: [refused], data: { state: 'forbidden' } },
  { path: 'signed-out', component: SignIn, canActivate: [signedOut], data: { state: 'signed-out' } },
  { path: 'status', component: Home },
  {
    path: '',
    component: Shell,
    canActivate: [signedIn],
    children: [
      { path: 'motorcycles', component: MotorcycleList, canActivate: [has('admin')] },
      { path: 'motorcycles/new', component: MotorcycleForm, canActivate: [has('admin')] },
      { path: 'notifications', component: NotificationList, canActivate: [has('admin')] },
      { path: 'registration', component: Registration, canActivate: [has('driver')] },
      { path: 'registration/sign-up', component: SignUpForm, canActivate: [has('driver')] },
      { path: 'registration/photo', component: LicencePhoto, canActivate: [has('driver')] },
      { path: 'rent', component: Available, canActivate: [has('driver')] },
      { path: 'rent/confirm', component: Confirm, canActivate: [has('driver'), somethingChosen] },
      { path: 'rentals', component: Rentals, canActivate: [has('driver')] },
      { path: 'rentals/:id', component: RentalView, canActivate: [has('driver')] },
      { path: 'rentals/:id/return', component: ReturnRental, canActivate: [has('driver')] },
      { path: 'rentals/:id/payment', component: Payment, canActivate: [has('driver')] },
    ],
  },
  { path: '**', component: NotFound },
];
