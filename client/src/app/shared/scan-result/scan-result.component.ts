import { Component, effect, input } from '@angular/core';

export type ScanOutcome = 'accepted' | 'refused' | 'attention';

export interface ShownResult {
  outcome: ScanOutcome;
  word: string;
  text: string;
}

/** The biggest thing on a work screen: a color, an icon, a word, a short reason and a sound. */
@Component({
  selector: 'pt-scan-result',
  template: `
    <div aria-live="assertive" aria-atomic="true">
      @if (result(); as shown) {
        <div class="result" [class]="shown.outcome">
          <svg viewBox="0 0 24 24" aria-hidden="true">
            @switch (shown.outcome) {
              @case ('accepted') {
                <path d="m4 12.5 5 5L20 6.5" />
              }
              @case ('refused') {
                <path d="M6 6l12 12M18 6 6 18" />
              }
              @default {
                <path d="M12 4v10m0 5v.5" />
              }
            }
          </svg>
          <div>
            <p class="word">{{ shown.word }}</p>
            <p class="text">{{ shown.text }}</p>
          </div>
        </div>
      } @else {
        <div class="result waiting">
          <p class="text">{{ waiting() }}</p>
        </div>
      }
    </div>
  `,
  styles: `
    .result {
      display: flex;
      align-items: center;
      gap: 40px;
      min-block-size: 188px;
      box-sizing: border-box;
      padding: 32px 48px;
      border-radius: var(--pt-radius-panel);
    }

    .accepted {
      background: var(--pt-ok);
      color: var(--pt-on-ok);
    }

    .refused {
      background: var(--pt-refused);
      color: var(--pt-on-refused);
    }

    .attention {
      background: var(--pt-attention);
      color: var(--pt-on-attention);
    }

    .waiting {
      border: 1px dashed var(--pt-line);
      color: var(--pt-text-quiet);
    }

    svg {
      flex: none;
      inline-size: 96px;
      block-size: 96px;
      fill: none;
      stroke: currentColor;
      stroke-width: 2.6;
      stroke-linecap: square;
    }

    /* A long word wraps. It is never cut off. */
    .result > div {
      min-inline-size: 0;
      overflow-wrap: anywhere;
    }

    p {
      margin: 0;
    }

    /* Receiving uses a smaller word. */
    .word {
      font-size: var(--pt-result-word, 64px);
      font-weight: 700;
      line-height: 1.1;
    }

    .text {
      font-size: 22px;
    }

    @media (width < 700px) {
      .result {
        flex-direction: column;
        align-items: start;
        gap: 12px;
        min-block-size: 0;
        padding: 20px;
      }

      svg {
        inline-size: 72px;
        block-size: 72px;
      }

      .word {
        font-size: 36px;
      }

      .text {
        font-size: 20px;
      }
    }
  `,
})
export class ScanResultComponent {
  readonly result = input<ShownResult | null>(null);
  readonly waiting = input('Waiting for a scan.');

  constructor() {
    effect(() => {
      const shown = this.result();
      if (shown) {
        playSound(shown.outcome);
      }
    });
  }
}

let audio: AudioContext | undefined;

/** One short high tone for accepted, two low tones for anything else. No sound files needed. */
function playSound(outcome: ScanOutcome): void {
  if (typeof AudioContext === 'undefined') {
    return;
  }

  audio ??= new AudioContext();
  const tones =
    outcome === 'accepted'
      ? [{ at: 0, hz: 1320 }]
      : [
          { at: 0, hz: 220 },
          { at: 0.2, hz: 220 },
        ];
  for (const tone of tones) {
    const oscillator = audio.createOscillator();
    const volume = audio.createGain();
    oscillator.type = outcome === 'accepted' ? 'sine' : 'square';
    oscillator.frequency.value = tone.hz;
    volume.gain.value = 0.08;
    oscillator.connect(volume).connect(audio.destination);
    const start = audio.currentTime + tone.at;
    oscillator.start(start);
    oscillator.stop(start + 0.14);
  }
}
