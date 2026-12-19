// Copyright (c) Martin Costello, 2016. All rights reserved.
// Licensed under the Apache 2.0 license. See the LICENSE file in the project root for full license information.

const units: [Intl.RelativeTimeFormatUnit, number][] = [
    ['year', 365 * 24 * 60 * 60],
    ['month', 30 * 24 * 60 * 60],
    ['day', 24 * 60 * 60],
    ['hour', 60 * 60],
    ['minute', 60],
];

/**
 * Formats a timestamp relative to the current time, such as "3 hours ago".
 * @param timestamp The timestamp to format, e.g. "2026-12-19 12:49:55Z".
 * @param now The current time.
 * @returns The formatted relative time, or null if the timestamp is not valid.
 */
export function relativeTime(
    timestamp: string | null,
    now: Date = new Date()
): string | null {
    if (!timestamp) {
        return null;
    }

    // Use the ISO 8601 date and time separator so the value is parsed consistently
    const value = new Date(timestamp.trim().replace(' ', 'T'));

    if (isNaN(value.getTime())) {
        return null;
    }

    const seconds = Math.round((value.getTime() - now.getTime()) / 1000);
    const formatter = new Intl.RelativeTimeFormat('en-GB', {
        numeric: 'always',
    });

    for (const [unit, secondsInUnit] of units) {
        if (Math.abs(seconds) >= secondsInUnit) {
            return formatter.format(Math.trunc(seconds / secondsInUnit), unit);
        }
    }

    return seconds > 0 ? 'in a few seconds' : 'a few seconds ago';
}
