// Copyright (c) Martin Costello, 2016. All rights reserved.
// Licensed under the Apache 2.0 license. See the LICENSE file in the project root for full license information.

import { GuidGenerator } from './GuidGenerator';
import { HashGenerator } from './HashGenerator';
import { MachineKeyGenerator } from './MachineKeyGenerator';

export class Tools {
    private readonly guid: GuidGenerator;
    private readonly hash: HashGenerator;
    private readonly key: MachineKeyGenerator;

    public constructor() {
        this.guid = new GuidGenerator();
        this.hash = new HashGenerator();
        this.key = new MachineKeyGenerator();
    }

    public initialize(): void {
        this.guid.initialize();
        this.hash.initialize();
        this.key.initialize();

        if (navigator.clipboard) {
            const buttons = document.querySelectorAll('.copy-button');

            for (const button of buttons) {
                button.addEventListener('click', async (event) => {
                    event.preventDefault();
                    await this.copy(button);
                });
            }
        }
    }

    private async copy(button: Element): Promise<void> {
        const selector = button.getAttribute('data-clipboard-target');
        const target = selector ? document.querySelector(selector) : null;

        if (!target) {
            return;
        }

        const text =
            target instanceof HTMLInputElement ||
            target instanceof HTMLTextAreaElement
                ? target.value
                : target.textContent;

        try {
            await navigator.clipboard.writeText(text ?? '');
        } catch (err: any) {
            console.warn('Failed to copy text to the clipboard: ', err);
        }
    }
}
