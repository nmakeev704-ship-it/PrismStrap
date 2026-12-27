#!/bin/zsh -f
cd -- "${0:A:h}" || exit 1
print 'PrismStrap — Discord Rich Presence'
print 'Скопируйте Application ID из General Information в Discord Developer Portal.'
print 'Этот номер будет публичным в исходниках и EXE. Не вставляйте токен или Client Secret.'
pattern='^[1-9][0-9]{16,19}$'
while true; do
  printf 'Application ID (только цифры, вставьте через Command+V, затем Enter) > '
  IFS= read -r appid || exit 1
  print
  [[ -z "$appid" ]] && exit 0
  if [[ "$appid" =~ $pattern ]] && [[ ${#appid} -lt 20 || "$appid" < 18446744073709551616 ]]; then
    print -r -- "$appid" > src/DiscordApplicationId.txt || exit 1
    print 'Application ID сохранён для следующей сборки PrismStrap. Окно можно закрыть.'
    exit 0
  fi
  print 'Неверный формат ID. Повторите ввод или нажмите Enter для выхода.'
done
