import { Component } from '@angular/core';
import { RouterOutlet } from '@angular/router';

/**
 * Root component — deliberately just an outlet. The sidebar/header chrome lives in
 * `@core/layout/shell`, which is routed, so that the login page can render without it.
 */
@Component({
  selector: 'app-root',
  imports: [RouterOutlet],
  templateUrl: './app.html',
  styleUrl: './app.scss',
})
export class App {}
