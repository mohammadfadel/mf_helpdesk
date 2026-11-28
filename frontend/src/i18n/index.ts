import i18n from 'i18next'
import { initReactI18next } from 'react-i18next'
import ar from './ar.json'
import en from './en.json'

void i18n.use(initReactI18next).init({
  resources: {
    en: { translation: en },
    ar: { translation: ar },
  },
  lng: localStorage.getItem('lang') ?? 'en',
  fallbackLng: 'en',
  interpolation: { escapeValue: false },
})

export function applyLanguage(language: string) {
  const next = language === 'ar' ? 'ar' : 'en'
  void i18n.changeLanguage(next)
  document.documentElement.lang = next
  document.documentElement.dir = next === 'ar' ? 'rtl' : 'ltr'
  localStorage.setItem('lang', next)
}

applyLanguage(i18n.language)
export default i18n
