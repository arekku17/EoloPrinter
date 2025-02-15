using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading.Tasks;
using ESC_POS_USB_NET.Printer;
using ESC_POS_USB_NET.Enums;
using QRCoder;

namespace EoloPrinter
{
    public class ImpresoraTermica
    {
        private static void ImprimirHeader(
            Printer printer,
            Bitmap image,
            string folio,
            string fecha,
            string nombreEstacionamiento,
            string tipoTicket,
            string direccionEstacionamiento)
        {
            //IMPRIME LOGO
            printer.Image(image);
            printer.NewLines(2);
            if (folio != "")
            {
                printer.BoldMode($"Folio: {folio}      Fecha: {fecha}");
            }
            else
            {
                printer.BoldMode($"Fecha: {fecha}");
            }

            // Folio y Mensaje de despedida
            printer.AlignCenter();
            printer.BoldMode($"{nombreEstacionamiento}");
            printer.AlignLeft();
            // Título de la reserva
            printer.BoldMode($"{tipoTicket}");
            // Dirección del estacionamiento
            printer.BoldMode("Dirección Estacionamiento:");
            printer.Append($"{direccionEstacionamiento}");
            printer.NewLines(2);

        }


        public async static Task PrintReservaPago(ReservaRequest datos)
        {
            try
            {

                //Variables
                int paddingHorizontalLogo = 400;
                int paddingVerticalLogo = 0;

                System.Text.EncodingProvider ppp = System.Text.CodePagesEncodingProvider.Instance;
                Encoding.RegisterProvider(ppp);
                Printer printer = new Printer("PRINT-EOLO", "IBM860");
                // Descargar y procesar el logo con padding
                Bitmap logoImage = await UtilsClass.GetBitmapFromUrlAsync(datos.UrlLogo);
                Bitmap logoImageWithPadding = UtilsClass.CrearImagenConPadding(logoImage, paddingHorizontalLogo, paddingVerticalLogo);

                // Header
                ImprimirHeader(printer, logoImageWithPadding, datos.IdReserva, datos.FechaActual, datos.NombreEstacionamiento, "Ticket de Pago", datos.Ubicacion);

                printer.NewLines(2);

                // Datos del vehículo
                printer.BoldMode("DATOS DEL VEHICULO");
                printer.NewLines(2);
                printer.Append($"ID Compañia: {datos.IDEmpresa}    Compañia: {datos.EmpresaCredito}");
                printer.Append($"Tipo de Vehículo: {datos.TipoVehiculo}");
                printer.Append($"Placa: {datos.PlacaVehiculo}");
                if (datos.TipoVehiculo == "Trailer" || datos.TipoVehiculo == "Trailer Doble Remolque")
                {
                    printer.Append($"Placa Caja 1: {datos.PlacaCaja1}");
                }
                if (datos.TipoVehiculo == "Trailer Doble Remolque")
                {
                    printer.Append($"Placa Caja 2: {datos.PlacaCaja2}");
                }
                printer.NewLines(2);

                // Datos de la reserva
                printer.BoldMode("DETALLES DE ATENCION");
                printer.NewLines(2);
                printer.Append($"Ingreso: {datos.FechaIngreso}");
                printer.Append($"Egreso: {datos.FechaSalida}");
                printer.Append($"Método de Pago: {datos.TipoPago}");
                printer.NewLines(2);
                printer.AlignCenter();
                printer.DoubleWidth2();
                printer.BoldMode($"Monto: ${datos.MontoPagado}");
                printer.NormalWidth();
                if (datos.TipoPago == "Crédito")
                {
                    printer.Append($"Credito a: {datos.EmpresaCredito}");
                }

                printer.NewLines(2);

                printer.AlignCenter();
                // Footer
                printer.Code39(datos.IdReserva);
                printer.AlignCenter();
                printer.CondensedMode(PrinterModeState.On);
                printer.Append("Para facturar ingresa a https://eolo.app/facturacion");
                printer.NewLines(2);
                printer.FullPaperCut();
                printer.PrintDocument();

                Console.WriteLine($"Impresión Exitosa");
            }
            catch (Exception ex)
            {
                // Opcional: registrar el error para depuración
                Console.WriteLine($"Error en la impresión: {ex.Message}");
                throw; // Propaga el error al controlador
            }
        }

        public async static Task PrintReservaSalida(ReservaRequest datos)
        {
            try
            {

                //Variables
                int paddingHorizontalLogo = 400;
                int paddingVerticalLogo = 0;

                System.Text.EncodingProvider ppp = System.Text.CodePagesEncodingProvider.Instance;
                Encoding.RegisterProvider(ppp);
                Printer printer = new Printer("PRINT-EOLO", "IBM860");
                // Descargar y procesar el logo con padding
                Bitmap logoImage = await UtilsClass.GetBitmapFromUrlAsync(datos.UrlLogo);
                Bitmap logoImageWithPadding = UtilsClass.CrearImagenConPadding(logoImage, paddingHorizontalLogo, paddingVerticalLogo);

                // Header
                ImprimirHeader(printer, logoImageWithPadding, datos.IdReserva, datos.FechaActual, datos.NombreEstacionamiento, "Ticket de Salida", datos.Ubicacion);

                printer.NewLines(2);

                // Datos del vehículo
                printer.BoldMode("DATOS DEL VEHICULO");
                printer.NewLines(2);
                printer.Append($"ID Compañia: {datos.IDEmpresa}    Compañia: {datos.EmpresaCredito}");
                printer.Append($"Tipo de Vehículo: {datos.TipoVehiculo}");
                printer.Append($"Placa: {datos.PlacaVehiculo}");
                if (datos.TipoVehiculo == "Trailer" || datos.TipoVehiculo == "Trailer Doble Remolque")
                {
                    printer.Append($"Placa Caja 1: {datos.PlacaCaja1}");
                }
                if (datos.TipoVehiculo == "Trailer Doble Remolque")
                {
                    printer.Append($"Placa Caja 2: {datos.PlacaCaja2}");
                }
                printer.NewLines(2);

                // Datos de la reserva
                printer.BoldMode("DETALLES DE ATENCION");
                printer.NewLines(2);
                printer.Append($"Ingreso: {datos.FechaIngreso}");
                printer.Append($"Egreso: {datos.FechaSalida}");

                printer.NewLines(2);

                printer.AlignCenter();
                // Footer
                printer.Code39(datos.IdReserva);
                printer.AlignCenter();
                printer.CondensedMode(PrinterModeState.On);
                printer.Append("Costo por reimpresión $200 pesos");
                printer.NewLines(2);
                printer.FullPaperCut();
                printer.PrintDocument();

                Console.WriteLine($"Impresión Exitosa");
            }
            catch (Exception ex)
            {
                // Opcional: registrar el error para depuración
                Console.WriteLine($"Error en la impresión: {ex.Message}");
                throw; // Propaga el error al controlador
            }
        }

        public async static Task PrintReservaEntrada(ReservaRequest datos)
        {
            try
            {
                //Variables
                int paddingHorizontalLogo = 400;
                int paddingVerticalLogo = 0;

                System.Text.EncodingProvider ppp = System.Text.CodePagesEncodingProvider.Instance;
                Encoding.RegisterProvider(ppp);
                Printer printer = new Printer("PRINT-EOLO", "IBM860");
                // Descargar y procesar el logo con padding
                Bitmap logoImage = await UtilsClass.GetBitmapFromUrlAsync(datos.UrlLogo);
                Bitmap logoImageWithPadding = UtilsClass.CrearImagenConPadding(logoImage, paddingHorizontalLogo, paddingVerticalLogo);

                // Header
                ImprimirHeader(printer, logoImageWithPadding, datos.IdReserva, datos.FechaActual, datos.NombreEstacionamiento, "Ticket de Entrada", datos.Ubicacion);

                printer.NewLines(2);

                // Datos del vehículo
                printer.BoldMode("DATOS DEL VEHICULO");
                printer.NewLines(2);
                printer.Append($"ID Compañia: {datos.IDEmpresa}    Compañia: {datos.EmpresaCredito}");
                printer.Append($"Tipo de Vehículo: {datos.TipoVehiculo}");
                printer.Append($"Placa: {datos.PlacaVehiculo}");
                if (datos.TipoVehiculo == "Trailer" || datos.TipoVehiculo == "Trailer Doble Remolque")
                {
                    printer.Append($"Placa Caja 1: {datos.PlacaCaja1}");
                }
                if (datos.TipoVehiculo == "Trailer Doble Remolque")
                {
                    printer.Append($"Placa Caja 2: {datos.PlacaCaja2}");
                }
                printer.NewLines(2);

                // Datos de la reserva
                printer.BoldMode("DATOS DE ATENCION");
                printer.NewLines(2);
                printer.Append($"Ingreso: {datos.FechaIngreso}");

                printer.NewLines(2);

                printer.AlignCenter();
                // Footer
                printer.Code39(datos.IdReserva);
                printer.AlignCenter();
                printer.CondensedMode(PrinterModeState.On);
                printer.Append("Costo por reimpresión $200 pesos");
                printer.NewLines(2);
                printer.FullPaperCut();
                printer.PrintDocument();

                Console.WriteLine($"Impresión Exitosa");
            }
            catch (Exception ex)
            {
                // Opcional: registrar el error para depuración
                Console.WriteLine($"Error en la impresión: {ex.Message}");
                throw; // Propaga el error al controlador
            }
        }

        public async static Task PrintReservaReingreso(ReservaRequest datos)
        {
            try
            {
                //Variables
                int paddingHorizontalLogo = 400;
                int paddingVerticalLogo = 0;

                System.Text.EncodingProvider ppp = System.Text.CodePagesEncodingProvider.Instance;
                Encoding.RegisterProvider(ppp);
                Printer printer = new Printer("PRINT-EOLO", "IBM860");
                // Descargar y procesar el logo con padding
                Bitmap logoImage = await UtilsClass.GetBitmapFromUrlAsync(datos.UrlLogo);
                Bitmap logoImageWithPadding = UtilsClass.CrearImagenConPadding(logoImage, paddingHorizontalLogo, paddingVerticalLogo);

                // Header
                ImprimirHeader(printer, logoImageWithPadding, datos.IdReserva, datos.FechaActual, datos.NombreEstacionamiento, "Ticket de Reingreso", datos.Ubicacion);

                printer.NewLines(2);

                // Datos del vehículo
                printer.BoldMode("DATOS DEL VEHICULO");
                printer.NewLines(2);
                printer.Append($"ID Compañia: {datos.IDEmpresa}    Compañia: {datos.EmpresaCredito}");
                printer.Append($"Tipo de Vehículo: {datos.TipoVehiculo}");
                printer.Append($"Placa: {datos.PlacaVehiculo}");

                if (datos.TipoVehiculo == "Trailer" || datos.TipoVehiculo == "Trailer Doble Remolque")
                {
                    printer.Append($"Placa Caja 1: {datos.PlacaCaja1}");
                }
                if (datos.TipoVehiculo == "Trailer Doble Remolque")
                {
                    printer.Append($"Placa Caja 2: {datos.PlacaCaja2}");
                }
               
                printer.NewLines(2);

                // Datos de la reserva
                printer.BoldMode("DATOS DE ATENCION");
                printer.NewLines(2);
                printer.Append($"Ingreso: {datos.FechaIngreso}");
                printer.Append($"Egreso Temporal: {datos.FechaSalida}");

                printer.NewLines(2);

                printer.AlignCenter();
                // Footer
                printer.Code39(datos.IdReserva);
                printer.AlignCenter();
                printer.CondensedMode(PrinterModeState.On);
                printer.Append("Costo por reimpresión $200 pesos");
                printer.NewLines(2);
                printer.FullPaperCut();
                printer.PrintDocument();

                Console.WriteLine($"Impresión Exitosa");
            }
            catch (Exception ex)
            {
                // Opcional: registrar el error para depuración
                Console.WriteLine($"Error en la impresión: {ex.Message}");
                throw; // Propaga el error al controlador
            }
        }

        public async static Task PrintServicioPago(ServicioRequest datos)
        {
            try
            {
                //Variables
                int paddingHorizontalLogo = 400;
                int paddingVerticalLogo = 0;

                System.Text.EncodingProvider ppp = System.Text.CodePagesEncodingProvider.Instance;
                Encoding.RegisterProvider(ppp);
                Printer printer = new Printer("PRINT-EOLO", "IBM860");
                // Descargar y procesar el logo con padding
                Bitmap logoImage = await UtilsClass.GetBitmapFromUrlAsync(datos.UrlLogo);
                Bitmap logoImageWithPadding = UtilsClass.CrearImagenConPadding(logoImage, paddingHorizontalLogo, paddingVerticalLogo);

                // Header
                ImprimirHeader(printer, logoImageWithPadding, datos.IdServicio, datos.FechaActual, datos.NombreEstacionamiento, "Ticket de Pago", datos.Ubicacion);

                printer.NewLines(2);

                if (datos.TipoVehiculo != "Persona")
                {
                    // Datos del vehículo
                    printer.BoldMode("DATOS DEL VEHICULO");
                    printer.NewLines(1);
                    printer.Append($"Placa: {datos.PlacaVehiculo}");
                    printer.Append($"Tipo de Vehículo: {datos.TipoVehiculo}");
                }

                printer.NewLines(2);

                // Datos de la reserva
                printer.BoldMode("DATOS DEL SERVICIO");
                printer.NewLines(2);
                printer.Append($"Descripción: {datos.DescripcionServicio}");
                printer.Append($"Fecha de Pago: {datos.FechaPago}");
                printer.Append($"Método de Pago: {datos.TipoPago}");
                printer.NewLines(2);
                printer.AlignCenter();
                printer.DoubleWidth2();
                printer.BoldMode($"Total: ${datos.MontoPagado}");

                printer.NewLines(2);


                // Footer
                printer.Code39(datos.IdServicio);
                printer.AlignCenter();
                printer.CondensedMode(PrinterModeState.On);
                printer.Append("Para facturar ingresa a https://eolo.app/facturacion");
                printer.NewLines(2);
                printer.FullPaperCut();
                printer.PrintDocument();

                Console.WriteLine($"Impresión Exitosa");
            }
            catch (Exception ex)
            {
                // Opcional: registrar el error para depuración
                Console.WriteLine($"Error en la impresión: {ex.Message}");
                throw; // Propaga el error al controlador
            }

        }


        public async static Task PrintCorte(CorteRequest datos)
        {
            try
            {
                System.Text.EncodingProvider ppp = System.Text.CodePagesEncodingProvider.Instance;
                Encoding.RegisterProvider(ppp);
                Printer printer = new Printer("PRINT-EOLO", "IBM860");

                //Variables
                int paddingHorizontalLogo = 400;
                int paddingVerticalLogo = 0;

                // Descargar y procesar el logo con padding
                Bitmap logoImage = await UtilsClass.GetBitmapFromUrlAsync(datos.UrlLogo);
                Bitmap logoImageWithPadding = UtilsClass.CrearImagenConPadding(logoImage, paddingHorizontalLogo, paddingVerticalLogo);

                // Header
                ImprimirHeader(printer, logoImageWithPadding, "", datos.FechaActual, datos.NombreEstacionamiento, $"Ticket de Corte", datos.Ubicacion);
                printer.NewLines(2);

                // Datos del corte
                printer.BoldMode("DATOS DEL PERSONAL");
                printer.Append($"Nombre: {datos.NombrePersonal}");
                printer.Append($"Teléfono: {datos.TelefonoPersonal}");

                printer.NewLines(2);

                // Datos del corte
                printer.BoldMode("DETALLES DEL CORTE");
                printer.Append($"Desde: {datos.FechaInicio}");
                printer.Append($"Hasta: {datos.FechaFin}");
                printer.NewLines(2);
                printer.BoldMode($"ESTACIONAMIENTO: ${datos.TotalReserva}");
                printer.NewLines(2);
                printer.BoldMode($"SERVICIOS: ${datos.TotalServicio}");
                printer.NewLines(2);
                printer.BoldMode($"Efectivo: ${datos.TotalEfectivo}");
                printer.NewLines(2);
                printer.BoldMode($"Transferencia: ${datos.TotalTransferencia}");
                printer.NewLines(2);
                printer.BoldMode($"Terminal: ${datos.TotalTarjeta}");
                printer.NewLines(2);
                printer.BoldMode($"Crédito: ${datos.TotalCredito}");
                printer.NewLines(2);
                printer.AlignCenter();
                printer.DoubleWidth2();
                printer.BoldMode($"Total: ${datos.Total}");
                printer.NewLines(2);

                printer.FullPaperCut();
                printer.PrintDocument();

                Console.WriteLine($"Impresión Exitosa");
            }
            catch (Exception ex)
            {
                // Opcional: registrar el error para depuración
                Console.WriteLine($"Error en la impresión: {ex.Message}");
                throw; // Propaga el error al controlador
            }
        }

    }
}
