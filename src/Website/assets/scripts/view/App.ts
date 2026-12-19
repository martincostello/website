// Copyright (c) Martin Costello, 2016. All rights reserved.
// Licensed under the Apache 2.0 license. See the LICENSE file in the project root for full license information.

import { relativeTime } from './RelativeTime';
import { Tools } from './Tools';
import { Tracking } from './Tracking';

export class App {
    constructor() {}

    async initialize() {
        const element = document.getElementById('build-date');

        if (element) {
            const timestamp = element.getAttribute('data-timestamp');
            const text = relativeTime(timestamp);

            if (text) {
                element.textContent = `| Last updated ${text}`;
            }
        }

        const tracking = new Tracking();
        tracking.initialize();

        const tools = new Tools();
        tools.initialize();
    }
}
