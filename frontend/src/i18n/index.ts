import en from './en.json';
import de from './de.json';
import ru from './ru.json';

export type Language = 'en' | 'de' | 'ru';

const translations: Record<Language, Record<string, string>> = {
  en,
  de,
  ru,
};

let currentLanguage: Language = 'en';

export function setLanguage(lang: Language) {
  currentLanguage = lang;
  if (typeof document !== 'undefined') {
    document.documentElement.lang = lang;
  }
}

export function getLanguage(): Language {
  return currentLanguage;
}

export function t(key: string, params?: Record<string, string | number>): string {
  const langTranslations = translations[currentLanguage];
  let text = langTranslations[key] || translations.en[key] || key;

  if (params) {
    text = text.replace(/\{\{(\w+)\}}/g, (_match, name) => {
      const value = params[name];
      return value !== undefined ? String(value) : `{{${name}}}`;
    });
  }

  return text;
}

export default { t, setLanguage, getLanguage };
