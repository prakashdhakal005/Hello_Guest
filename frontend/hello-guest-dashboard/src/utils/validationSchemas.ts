import { z } from 'zod';

export const phoneRegex = /^(\+?[1-9]\d{7,14}|[6-9]\d{9})$/;
export const slugRegex = /^[a-z0-9-]+$/;
export const codeRegex = /^[A-Za-z0-9_-]+$/;

export const phoneSchema = z
  .string()
  .trim()
  .min(1, 'Mobile / WhatsApp number is required')
  .regex(phoneRegex, 'Enter a valid 10-digit Indian mobile or E.164 number (e.g. +919820012345)');

export const strongPasswordSchema = z
  .string()
  .min(8, 'Password must be at least 8 characters')
  .max(128, 'Password is too long')
  .regex(/[A-Z]/, 'Must include at least one uppercase letter')
  .regex(/[a-z]/, 'Must include at least one lowercase letter')
  .regex(/[0-9]/, 'Must include at least one digit');

export const optionalEmailSchema = z
  .string()
  .trim()
  .email('Enter a valid email address')
  .max(256)
  .optional()
  .or(z.literal(''));

export function isValidDayMonth(month: number, day: number): boolean {
  if (month < 1 || month > 12 || day < 1 || day > 31) return false;
  const maxDays = [31, 29, 31, 30, 31, 30, 31, 31, 30, 31, 30, 31][month - 1];
  return day <= maxDays;
}

export function validateLogoFile(file: File): string | null {
  const allowedTypes = ['image/png', 'image/jpeg', 'image/webp'];
  const allowedExts = ['.png', '.jpg', '.jpeg', '.webp'];
  const lowerName = file.name.toLowerCase();
  const hasValidExt = allowedExts.some((ext) => lowerName.endsWith(ext));

  if (!allowedTypes.includes(file.type) && !hasValidExt) {
    return 'Only PNG, JPG, or WebP images are allowed.';
  }
  if (file.size > 2 * 1024 * 1024) {
    return 'Logo image must be 2 MB or smaller.';
  }
  return null;
}
