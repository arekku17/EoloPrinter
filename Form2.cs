using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Drawing;
using System.Linq;
using System.Net;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace EoloPrinter
{

    public partial class Form2 : Form
    {
        private HttpListener _httpListener;
        private CancellationTokenSource _cancellationTokenSource; // Token para cancelar el servidor

        public Form2()
        {
            InitializeComponent();
            StartServer();
        }

        private void StartServer()
        {
            _httpListener = new HttpListener();
            _httpListener.Prefixes.Add("http://localhost:5000/"); // Cambia el puerto si es necesario
            _httpListener.Start();

            _cancellationTokenSource = new CancellationTokenSource();
            Task.Run(() => HandleRequests(_cancellationTokenSource.Token));
        }

        private async Task HandleRequests(CancellationToken cancellationToken)
        {
            while (_httpListener.IsListening && !cancellationToken.IsCancellationRequested)
            {
                try
                {

                    // Verificar si se debe detener el servidor
                    if (cancellationToken.IsCancellationRequested)
                        break;


                    var context = await _httpListener.GetContextAsync();
                    var request = context.Request;
                    var response = context.Response;

                    // Configurar CORS headers
                    response.Headers.Add("Access-Control-Allow-Origin", "https://eolo.app");
                    response.Headers.Add("Access-Control-Allow-Methods", "GET, POST, OPTIONS");
                    response.Headers.Add("Access-Control-Allow-Headers", "Content-Type");

                    // Manejar la solicitud OPTIONS para CORS preflight
                    if (request.HttpMethod == "OPTIONS")
                    {
                        response.StatusCode = (int)HttpStatusCode.OK;
                        response.Close();
                        continue;
                    }

                    string responseText = request.HttpMethod == "POST" ? await HandlePostRequest(request) : "Método no soportado";

                    byte[] buffer = Encoding.UTF8.GetBytes(responseText);
                    response.ContentLength64 = buffer.Length;
                    await response.OutputStream.WriteAsync(buffer, 0, buffer.Length);

                    response.OutputStream.Close();
                }
                catch (ObjectDisposedException)
                {
                    // Este error puede ocurrir si el _httpListener ya se ha detenido
                    Console.WriteLine("El servidor ha sido detenido.");
                    break;
                }
                catch (Exception ex)
                {
                    // Captura cualquier otro error que ocurra durante el manejo de la solicitud
                    if (!cancellationToken.IsCancellationRequested)
                    {
                        MessageBox.Show($"Error handling request: {ex.Message}");
                    }
                }
            }
        }

        private async Task<string> HandlePostRequest(HttpListenerRequest request)
        {
            string responseText;
            try
            {
                using (var reader = new StreamReader(request.InputStream, request.ContentEncoding))
                {
                    string requestBody = await reader.ReadToEndAsync();

                    switch (request.RawUrl.ToLower())
                    {
                        case "/impresora/pago-reserva":
                        case "/impresora/entrada-reserva":
                        case "/impresora/salida-reserva":
                        case "/impresora/reingreso-reserva":
                            var reservaRequest = JsonSerializer.Deserialize<ReservaRequest>(requestBody);
                            responseText = await HandleReservaRequests(request.RawUrl.ToLower(), reservaRequest);
                            break;

                        case "/impresora/pago-servicio":
                            var servicioRequest = JsonSerializer.Deserialize<ServicioRequest>(requestBody);
                            await ImpresoraTermica.PrintServicioPago(servicioRequest);
                            responseText = CreateResponse("Impresión de pago de servicio realizada con éxito");
                            break;

                        case "/impresora/corte":
                            var corteRequest = JsonSerializer.Deserialize<CorteRequest>(requestBody);
                            await ImpresoraTermica.PrintCorte(corteRequest);
                            responseText = CreateResponse("Impresión de corte realizada con éxito");
                            break;

                        default:
                            responseText = CreateErrorResponse("Ruta no encontrada");
                            break;
                    }
                }
            }
            catch (Exception ex)
            {
                responseText = CreateErrorResponse("Error en la impresión", ex.Message);
            }

            return responseText;
        }

        private async Task<string> HandleReservaRequests(string route, ReservaRequest request)
        {
            switch (route)
            {
                case "/impresora/pago-reserva":
                    await ImpresoraTermica.PrintReservaPago(request);
                    return CreateResponse("Impresión de pago de reserva realizada con éxito");

                case "/impresora/entrada-reserva":
                    await ImpresoraTermica.PrintReservaEntrada(request);
                    return CreateResponse("Impresión de entrada de reserva realizada con éxito");

                case "/impresora/salida-reserva":
                    await ImpresoraTermica.PrintReservaSalida(request);
                    return CreateResponse("Impresión de salida de reserva realizada con éxito");

                case "/impresora/reingreso-reserva":
                    await ImpresoraTermica.PrintReservaReingreso(request);
                    return CreateResponse("Impresión de reingreso de reserva realizada con éxito");

                default:
                    return CreateErrorResponse("Ruta de reserva no encontrada");
            }
        }

        private string CreateResponse(string message)
        {
            return JsonSerializer.Serialize(new { mensaje = message });
        }

        private string CreateErrorResponse(string message, string detail = null)
        {
            return JsonSerializer.Serialize(new { mensaje = message, detalle = detail });
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            try
            {
                // Cancelar el hilo de manejo de solicitudes
                _cancellationTokenSource.Cancel();
                _httpListener?.Stop();
                Application.Exit();
                // Esperar un breve momento para asegurar que el servidor termine correctamente
                Task.Delay(500).Wait();
            }
            catch (Exception ex)
            {
                // Manejar cualquier error durante el cierre
                Console.WriteLine($"Error al detener el _httpListener: {ex.Message}");
            }

            base.OnFormClosing(e);
        }

        private void label2_Click(object sender, EventArgs e)
        {

        }
    }

    public class ReservaRequest
    {
        public required string NombreEstacionamiento { get; set; } // Nombre del estacionamiento
        public required string Ubicacion { get; set; } // Dirección del estacionamiento
        public required string PlacaVehiculo { get; set; } // Placa del vehículo
        public required string PlacaCaja1 { get; set; } // Placa Caja 1
        public required string PlacaCaja2 { get; set; } // Placa Caja 2
        public required string TipoVehiculo { get; set; } // Tipo de vehículo
        public required string FechaIngreso { get; set; } // Fecha y hora de entrada
        public required string FechaSalida { get; set; } // Fecha y hora de salida
        public required string IDEmpresa { get; set; } // Placa Caja 2
        public required string EmpresaCredito { get; set; } // Costo por hora
        public required string TipoPago { get; set; } // Método de pago
        public required string MontoPagado { get; set; } // Monto pagado
        public required string IdReserva { get; set; } // Folio o ID de la reserva
        public required string UrlLogo { get; set; } // URL del logo para imprimir
        public required string FechaActual { get; set; } // Fecha y hora actual

    }

    public class ServicioRequest
    {
        public required string NombreEstacionamiento { get; set; }
        public required string Ubicacion { get; set; } // Dirección del estacionamiento
        public required string PlacaVehiculo { get; set; } // Placa del vehículo
        public required string TipoVehiculo { get; set; } // Tipo de vehículo
        public required string DescripcionServicio { get; set; } // Descripción del servicio
        public required string FechaSolicitud { get; set; } // Fecha y hora de solicitud
        public required string FechaPago { get; set; } // Fecha y hora de pago
        public required string TipoPago { get; set; } // Método de pago
        public required string MontoPagado { get; set; } // Monto pagado
        public required string IdServicio { get; set; } // Folio o ID del servicio
        public required string UrlLogo { get; set; } // URL del logo para imprimir
        public required string FechaActual { get; set; } // Fecha y hora actual
    }

    public class CorteRequest
    {
        public required string TipoCorte { get; set; } // Tipo de corte
        public required string FechaActual { get; set; } // Fecha y hora actual
        public required string NombreEstacionamiento { get; set; } // Nombre del estacionamiento
        public required string Ubicacion { get; set; } // Dirección del estacionamiento
        public required string NombrePersonal { get; set; } // Nombre de la persona que realiza el corte
        public required string TelefonoPersonal { get; set; } // Nombre de la persona que realiza el corte
        public required string FechaInicio { get; set; } // Fecha Inicio del Corte
        public required string FechaFin { get; set; } // Fecha Fin del Corte
        public required string TotalEfectivo { get; set; } // Total de efectivo
        public required string TotalTarjeta { get; set; } // Total de tarjeta
        public required string TotalTransferencia { get; set; } // Total de tarjeta
        public required string TotalCredito { get; set; } // Total de crédito
        public required string TotalReserva { get; set; } // Total de Reserva
        public required string TotalServicio { get; set; } // Total de Servicio
        public required string Total { get; set; } // Total de todo
        public required string UrlLogo { get; set; } // URL del logo para imprimir

    }
}
