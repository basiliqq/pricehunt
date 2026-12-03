import { Pipe, PipeTransform } from '@angular/core';

/** Shows a duration given in milliseconds as seconds: 812 becomes "0.81 s". */
@Pipe({ name: 'duration' })
export class DurationPipe implements PipeTransform {
  transform(milliseconds: number | null | undefined): string {
    return milliseconds == null ? '' : `${(milliseconds / 1000).toFixed(2)} s`;
  }
}
