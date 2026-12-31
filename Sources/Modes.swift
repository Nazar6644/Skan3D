import SwiftUI

enum ScanMode: String, Identifiable, CaseIterable {
    case small, object, laptop, mesh, room, photos, measureRoom, measureObject
    var id: String { rawValue }
    /// Порядок на стрічці: від найменшого до найбільшого.
    static let tape: [ScanMode] = [.small, .object, .laptop, .mesh, .room]

    var title: String {
        switch self {
        case .small: return "Дрібний предмет"
        case .object: return "Предмет"
        case .laptop: return "Скан для ноутбука"
        case .mesh: return "Вільний скан"
        case .room: return "Приміщення"
        case .photos: return "Фото для комп'ютера"
        case .measureRoom: return "Кімнату"
        case .measureObject: return "Предмет"
        }
    }
    var detail: String {
        switch self {
        case .small: return "Деталь чи фігурка. Крутиш її перед камерою"
        case .object: return "Кухоль, іграшка, ваза. Обходиш навколо"
        case .laptop: return "Крісло, стіл. Детально, модель складе ноутбук"
        case .mesh: return "Авто, меблі, двір. Швидко, груба форма"
        case .room: return "Стіни з фото, вікна, меблі та план із розмірами"
        case .photos: return "Серія фото в архіві для Meshroom чи RealityScan"
        case .measureRoom: return "Стіни, вікна, площа"
        case .measureObject: return "До міліметрів"
        }
    }
    /// Від якого розміру речі режим працює добре.
    var from: String {
        switch self {
        case .small: return "2 см"
        case .object: return "15 см"
        case .laptop: return "50 см"
        case .mesh: return "1 м"
        case .room: return "3 м"
        default: return ""
        }
    }
    var icon: String {
        switch self {
        case .measureRoom: return "square.split.bottomrightquarter"
        case .measureObject: return "ruler"
        default: return "photo.stack"
        }
    }
    var guide: [(icon: String, text: String)] {
        switch self {
        case .small: return [
            ("sun.max", "Постав річ на однотонне тло біля лампи. Блискуче припудри тальком."),
            ("arrow.triangle.2.circlepath", "Увімкни «Авто» і потроху повертай річ: коло прямо, потім коло трохи згори."),
            ("ruler", "Зроби 40–80 фото. Наприкінці введеш розмір у міліметрах.")]
        case .object: return [
            ("sun.max", "Потрібне яскраве рівне світло. Скло й дзеркала не вийдуть."),
            ("viewfinder", "Підтягни рамку під розмір предмета й почни знімати."),
            ("figure.walk", "Повільно обійди предмет, сам він має стояти нерухомо.")]
        case .laptop: return [
            ("record.circle", "Натисни запис і повільно веди камерою за 0,5–1,5 м від речі."),
            ("arrow.triangle.2.circlepath", "Зроби два кола на різній висоті, щоб не лишилося дірок."),
            ("laptopcomputer", "Не закривай додаток, доки запис передається. Модель складе ноутбук.")]
        case .mesh: return [
            ("viewfinder", "Води камерою, доки кольорова сітка не вкриє річ."),
            ("tortoise", "Рухайся повільно: так форма точніша."),
            ("scissors", "Зайве довкола потім обріжеш у Blender.")]
        case .room: return [
            ("figure.walk", "Іди колом за крок-два від стін і тримай телефон на протилежну стіну. Фото зробляться самі."),
            ("map", "Жовте на мініплані ще без фото: наведи туди камеру. Щит чи стояк зніми кнопкою «Фото місця»."),
            ("curtains.closed", "Дзеркала завісь: крізь них сканер бачить зайву кімнату.")]
        case .photos: return [
            ("photo.stack", "Обходь предмет: сусідні фото мають перекриватися на дві третини."),
            ("lock.open.rotation", "Зроби 40–80 знімків з різної висоти.")]
        case .measureRoom: return [
            ("arrow.left.and.right", "Повільно веди камерою вздовж стін: розміри з'являться самі."),
            ("plus", "Наведи хрестик на стіну чи вікно, щоб побачити площу.")]
        case .measureObject: return [
            ("arrow.down.to.line", "Тримай телефон прямо над предметом, за 25–50 см."),
            ("square.dashed", "Предмет має лежати на рівній однотонній поверхні.")]
        }
    }
}

/// Коротка підказка перед першим запуском режиму.
struct GuideView: View {
    let mode: ScanMode
    let start: () -> Void
    let close: () -> Void
    var body: some View {
        VStack(alignment: .leading, spacing: 26) {
            HStack { CloseButton(action: close); Spacer() }
            Spacer(minLength: 0)
            Text([.measureRoom, .measureObject].contains(mode) ? "Виміряти \(mode.title.lowercased())" : mode.title)
                .font(.system(size: 34, weight: .bold)).foregroundStyle(Ink.ink)
            ForEach(mode.guide, id: \.text) { step in
                HStack(alignment: .top, spacing: 16) {
                    Image(systemName: step.icon).font(.title2).foregroundStyle(Ink.petrol).frame(width: 34)
                    Text(step.text).font(.title3).foregroundStyle(Ink.ink).fixedSize(horizontal: false, vertical: true)
                }
            }
            Spacer()
            Button(action: start) { Text("Почати").frame(maxWidth: .infinity) }.buttonStyle(TapeButton())
        }
        .padding(24)
        .frame(maxWidth: .infinity, maxHeight: .infinity, alignment: .leading)
        .background(Ink.paper.ignoresSafeArea())
    }
}

struct ScanFlow: View {
    let mode: ScanMode
    @Environment(\.dismiss) private var dismiss
    @AppStorage private var seen: Bool
    init(mode: ScanMode) {
        self.mode = mode
        _seen = AppStorage(wrappedValue: false, "guide.\(mode.rawValue)")
    }
    var body: some View {
        if seen { ScanScreen(mode: mode) } else { GuideView(mode: mode, start: { seen = true }, close: { dismiss() }) }
    }
}
