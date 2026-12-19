// Copyright (c) Martin Costello, 2016. All rights reserved.
// Licensed under the Apache 2.0 license. See the LICENSE file in the project root for full license information.

import { describe, expect, test } from 'vitest';
import { relativeTime } from './RelativeTime';

describe('relativeTime', () => {
    const now = new Date('2026-12-19T12:00:00Z');

    test.each([
        ['2026-12-19 11:59:30Z', 'a few seconds ago'],
        ['2026-12-19 11:59:00Z', '1 minute ago'],
        ['2026-12-19 11:15:00Z', '45 minutes ago'],
        ['2026-12-19 11:00:00Z', '1 hour ago'],
        ['2026-12-19 00:30:00Z', '11 hours ago'],
        ['2026-12-18 12:00:00Z', '1 day ago'],
        ['2026-12-01 12:00:00Z', '18 days ago'],
        ['2026-11-19 12:00:00Z', '1 month ago'],
        ['2026-06-19 12:00:00Z', '6 months ago'],
        ['2025-12-19 12:00:00Z', '1 year ago'],
        ['2023-12-19 12:00:00Z', '3 years ago'],
        ['2026-12-19T11:00:00Z', '1 hour ago'],
        ['2026-12-19 12:00:00Z', 'a few seconds ago'],
        ['2026-12-19 12:00:30Z', 'in a few seconds'],
        ['2026-12-19 12:01:00Z', 'in 1 minute'],
        ['2026-12-19 14:00:00Z', 'in 2 hours'],
    ])('formats %s as "%s"', (timestamp, expected) => {
        expect(relativeTime(timestamp, now)).toBe(expected);
    });

    test.each([[null], [''], ['not a date']])(
        'returns null for %s',
        (timestamp) => {
            expect(relativeTime(timestamp, now)).toBeNull();
        }
    );
});
